"""Small character-level causal Transformer, trained from scratch."""
import argparse
import math
import re
from pathlib import Path
import torch
from torch import nn
from torch.nn import functional as F

ROOT = Path(__file__).resolve().parent
BLOCK_SIZE, WIDTH, HEADS, LAYERS, DROPOUT = 128, 128, 4, 4, 0.1


def latest_checkpoint():
    versions = []
    for path in ROOT.glob('Ultron-V0.00.*.pth'):
        match = re.fullmatch(r'Ultron-V0\.00\.(\d{2})\.pth', path.name, re.IGNORECASE)
        if match:
            versions.append((int(match.group(1)), path))
    return max(versions, default=(0, ROOT / 'Ultron-V0.00.01.pth'))[1]


class Tokenizer:
    def __init__(self, text):
        self.itos = ['<UNK>'] + sorted(set(text))
        self.stoi = {char: i for i, char in enumerate(self.itos)}

    def encode(self, text):
        return [self.stoi.get(char, 0) for char in text]

    def decode(self, ids):
        return ''.join(self.itos[i] for i in ids)

    @classmethod
    def from_vocabulary(cls, vocabulary):
        tokenizer = cls('')
        tokenizer.itos = vocabulary
        tokenizer.stoi = {char: i for i, char in enumerate(vocabulary)}
        return tokenizer


class MultiHeadAttention(nn.Module):
    def __init__(self):
        super().__init__()
        self.q = nn.Linear(WIDTH, WIDTH)
        self.k = nn.Linear(WIDTH, WIDTH)
        self.v = nn.Linear(WIDTH, WIDTH)
        self.out = nn.Linear(WIDTH, WIDTH)
        self.dropout = nn.Dropout(DROPOUT)
        self.register_buffer('mask', torch.tril(torch.ones(BLOCK_SIZE, BLOCK_SIZE, dtype=torch.bool)))

    def forward(self, x):
        batch, length, width = x.shape
        def split(t):
            return t.reshape(batch, length, HEADS, width // HEADS).transpose(1, 2)
        q, k, v = split(self.q(x)), split(self.k(x)), split(self.v(x))
        scores = q @ k.transpose(-2, -1) / math.sqrt(width // HEADS)
        scores = scores.masked_fill(~self.mask[:length, :length], float('-inf'))
        weights = self.dropout(F.softmax(scores, dim=-1))
        result = (weights @ v).transpose(1, 2).contiguous().reshape(batch, length, width)
        return self.dropout(self.out(result))


class Block(nn.Module):
    def __init__(self):
        super().__init__()
        self.norm1, self.norm2 = nn.LayerNorm(WIDTH), nn.LayerNorm(WIDTH)
        self.attention = MultiHeadAttention()
        self.ffn = nn.Sequential(nn.Linear(WIDTH, WIDTH * 4), nn.ReLU(),
                                 nn.Linear(WIDTH * 4, WIDTH), nn.Dropout(DROPOUT))

    def forward(self, x):
        x = x + self.attention(self.norm1(x))
        return x + self.ffn(self.norm2(x))


class Ultron(nn.Module):
    def __init__(self, vocab_size):
        super().__init__()
        self.token = nn.Embedding(vocab_size, WIDTH)
        self.position = nn.Embedding(BLOCK_SIZE, WIDTH)
        self.dropout = nn.Dropout(DROPOUT)
        self.blocks = nn.Sequential(*(Block() for _ in range(LAYERS)))
        self.norm = nn.LayerNorm(WIDTH)
        self.head = nn.Linear(WIDTH, vocab_size)
        self.apply(self.initialize)

    @staticmethod
    def initialize(module):
        if isinstance(module, (nn.Linear, nn.Embedding)):
            nn.init.normal_(module.weight, mean=0, std=0.02)
            if isinstance(module, nn.Linear) and module.bias is not None:
                nn.init.zeros_(module.bias)

    def forward(self, ids, targets=None):
        length = ids.shape[1]
        if length == 0 or length > BLOCK_SIZE:
            raise ValueError('Sequence length must be between 1 and 128.')
        x = self.dropout(self.token(ids) + self.position(torch.arange(length, device=ids.device)))
        logits = self.head(self.norm(self.blocks(x)))
        loss = None if targets is None else F.cross_entropy(logits.reshape(-1, logits.size(-1)), targets.reshape(-1))
        return logits, loss

    @torch.no_grad()
    def generate(self, ids, max_new_tokens=120, temperature=0.7, top_k=20, stop_id=None):
        if temperature <= 0 or top_k <= 0:
            raise ValueError('Temperature and top_k must be positive.')
        for _ in range(max_new_tokens):
            logits = self(ids[:, -BLOCK_SIZE:])[0][:, -1, :] / temperature
            logits[:, 0] = float('-inf')
            cutoff = torch.topk(logits, min(top_k, logits.size(-1))).values[:, -1:]
            probs = F.softmax(logits.masked_fill(logits < cutoff, float('-inf')), dim=-1)
            next_id = torch.multinomial(probs, 1)
            ids = torch.cat((ids, next_id), dim=1)
            if stop_id is not None and (next_id == stop_id).all():
                break
        return ids


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--data', type=Path, default=ROOT / 'dataset.txt')
    parser.add_argument('--checkpoint', type=Path, default=latest_checkpoint())
    parser.add_argument('--steps', type=int, default=3000)
    args = parser.parse_args()
    torch.manual_seed(42)
    device = torch.device('cuda' if torch.cuda.is_available() else 'cpu')
    text = args.data.read_text(encoding='utf-8')
    if len(text) <= BLOCK_SIZE:
        raise ValueError('Dataset must contain more than 128 characters.')
    checkpoint = torch.load(args.checkpoint, map_location=device, weights_only=True) if args.checkpoint.exists() else None
    tokenizer = Tokenizer.from_vocabulary(checkpoint['vocabulary']) if checkpoint else Tokenizer(text)
    data = torch.tensor(tokenizer.encode(text), dtype=torch.long)
    model = Ultron(len(tokenizer.itos)).to(device)
    print(f'Device: {device}; vocabulary: {len(tokenizer.itos)}; parameters: {sum(p.numel() for p in model.parameters())}')
    if checkpoint is not None:
        model.load_state_dict(checkpoint['model_state'])
        print('Loaded checkpoint.')
    else:
        optimizer = torch.optim.AdamW(model.parameters(), lr=3e-4)
        model.train()
        for step in range(args.steps):
            starts = torch.randint(len(data) - BLOCK_SIZE, (16,))
            x = torch.stack([data[i:i + BLOCK_SIZE] for i in starts]).to(device)
            y = torch.stack([data[i + 1:i + BLOCK_SIZE + 1] for i in starts]).to(device)
            loss = model(x, y)[1]
            optimizer.zero_grad(set_to_none=True)
            loss.backward()
            nn.utils.clip_grad_norm_(model.parameters(), 1.0)
            optimizer.step()
            if step % 100 == 0:
                print(f'Step {step}/{args.steps} | loss {loss.item():.4f}', flush=True)
        if args.steps <= 0:
            raise ValueError('Training steps must be positive.')
        torch.save({'model_state': model.state_dict(), 'vocabulary': tokenizer.itos}, args.checkpoint)
        print('Checkpoint saved.')
    model.eval()
    print('Ultron V1 is online. Type exit to quit.')
    history = ''
    while True:
        try:
            message = input('You: ').strip()
        except EOFError:
            break
        if message.lower() == 'exit':
            break
        if not message:
            continue
        prompt = tokenizer.encode(history + f'User: {message}\nAssistant:')
        ids = torch.tensor([prompt], dtype=torch.long, device=device)
        result = model.generate(ids, stop_id=tokenizer.stoi.get('\n'))
        response = tokenizer.decode(result[0, len(prompt):].tolist()).strip()
        print('Ultron:', response)
        history = (history + f'User: {message}\nAssistant: {response}\n')[-BLOCK_SIZE:]


if __name__ == '__main__':
    main()
