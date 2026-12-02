"""Train the scratch Transformer on user-to-assistant replies."""
import argparse
import random
import sys
from pathlib import Path
import torch
from torch.nn import functional as F
from ultron import BLOCK_SIZE, ROOT, Tokenizer, Ultron

sys.path.insert(0, str(ROOT / '.dataset-deps'))
import pyarrow.parquet as pq


def pairs(path):
    result = []
    for row in pq.read_table(path, columns=['messages']).to_pylist():
        messages = row['messages']
        for a, b in zip(messages, messages[1:]):
            if a['role'] == 'user' and b['role'] == 'assistant':
                user = ' '.join(a['content'].split())
                reply = ' '.join(b['content'].split())
                if user and reply:
                    result.append((user, reply))
    return result


def make_batch(items, tokenizer, device, batch_size=16):
    inputs, targets = [], []
    for user, answer in random.choices(items, k=batch_size):
        prefix = tokenizer.encode('User: ' + user[-70:] + '\nAssistant:')
        reply = tokenizer.encode(' ' + answer[:100] + '\n')
        sequence = (prefix + reply)[:BLOCK_SIZE + 1]
        n = len(sequence) - 1
        x = sequence[:-1] + [0] * (BLOCK_SIZE - n)
        y = [-100] * (len(prefix) - 1) + sequence[len(prefix):]
        y = y[:n] + [-100] * (BLOCK_SIZE - n)
        inputs.append(x)
        targets.append(y)
    return torch.tensor(inputs, device=device), torch.tensor(targets, device=device)


@torch.no_grad()
def evaluate(model, items, tokenizer, device):
    state = random.getstate()
    random.seed(12345)
    model.eval()
    losses = []
    for _ in range(20):
        x, y = make_batch(items, tokenizer, device)
        logits, _ = model(x)
        losses.append(F.cross_entropy(logits.reshape(-1, logits.size(-1)), y.reshape(-1)).item())
    random.setstate(state)
    model.train()
    return sum(losses) / len(losses)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--steps', type=int, default=2000)
    parser.add_argument('--output', type=Path, default=ROOT / 'reply-candidate.pth')
    args = parser.parse_args()
    if args.steps <= 0 or args.output.exists():
        parser.error('Steps must be positive and the output must not exist.')
    random.seed(42)
    torch.manual_seed(42)
    torch.set_num_threads(min(4, torch.get_num_threads()))
    device = torch.device('cuda' if torch.cuda.is_available() else 'cpu')
    checkpoint = torch.load(ROOT / 'smalltalk-extended.pth', map_location=device, weights_only=True)
    tokenizer = Tokenizer.from_vocabulary(checkpoint['vocabulary'])
    model = Ultron(len(tokenizer.itos)).to(device)
    model.load_state_dict(checkpoint['model_state'])
    train = pairs(ROOT / 'everyday-train.parquet')
    test = pairs(ROOT / 'everyday-test.parquet')
    if not train or not test:
        raise ValueError('Training and test pairs must not be empty.')
    print(f'Device: {device}; train pairs: {len(train)}; test pairs: {len(test)}', flush=True)
    optimizer = torch.optim.AdamW(model.parameters(), lr=1e-4)
    for step in range(args.steps):
        x, y = make_batch(train, tokenizer, device)
        logits, _ = model(x)
        loss = F.cross_entropy(logits.reshape(-1, logits.size(-1)), y.reshape(-1))
        optimizer.zero_grad(set_to_none=True)
        loss.backward()
        torch.nn.utils.clip_grad_norm_(model.parameters(), 1.0)
        optimizer.step()
        if (step + 1) % 500 == 0 or step == 0:
            val = evaluate(model, test, tokenizer, device)
            print(f'Step {step + 1}/{args.steps} | reply loss {loss.item():.4f} | held-out reply loss {val:.4f}', flush=True)
    torch.save({'model_state': model.state_dict(), 'vocabulary': tokenizer.itos,
                'training_steps': args.steps, 'source': 'everyday-conversations-llama3.1-2k',
                'validation_loss': val}, args.output)
    print(f'Saved {args.output}', flush=True)


if __name__ == '__main__':
    main()
