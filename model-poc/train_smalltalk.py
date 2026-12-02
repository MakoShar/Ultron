"""Train a candidate checkpoint on small talk and evaluate held-out loss."""
import argparse
from pathlib import Path
import torch
from ultron import BLOCK_SIZE, ROOT, Tokenizer, Ultron


def batch(data, batch_size, device, generator=None):
    starts = torch.randint(len(data) - BLOCK_SIZE, (batch_size,), generator=generator)
    x = torch.stack([data[i:i + BLOCK_SIZE] for i in starts]).to(device)
    y = torch.stack([data[i + 1:i + BLOCK_SIZE + 1] for i in starts]).to(device)
    return x, y


@torch.no_grad()
def evaluate(model, data, device):
    model.eval()
    generator = torch.Generator().manual_seed(1234)
    losses = []
    for _ in range(20):
        x, y = batch(data, 16, device, generator)
        losses.append(model(x, y)[1].item())
    model.train()
    return sum(losses) / len(losses)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--steps', type=int, default=3000)
    parser.add_argument('--output', type=Path, default=ROOT / 'smalltalk-candidate.pth')
    parser.add_argument('--resume', type=Path, help='Continue from an existing candidate checkpoint')
    args = parser.parse_args()
    if args.steps <= 0 or args.output.exists():
        parser.error('Steps must be positive and output must not already exist.')
    torch.manual_seed(42)
    torch.set_num_threads(min(4, torch.get_num_threads()))
    device = torch.device('cuda' if torch.cuda.is_available() else 'cpu')
    train_text = (ROOT / 'smalltalk-train.txt').read_text(encoding='utf-8')
    identity_text = (ROOT / 'dataset.txt').read_text(encoding='utf-8')
    validation_text = (ROOT / 'smalltalk-validation.txt').read_text(encoding='utf-8')
    tokenizer = Tokenizer(train_text + identity_text)
    train = torch.tensor(tokenizer.encode(train_text), dtype=torch.long)
    identity = torch.tensor(tokenizer.encode(identity_text), dtype=torch.long)
    validation = torch.tensor(tokenizer.encode(validation_text), dtype=torch.long)
    unknown = sum(1 for i in tokenizer.encode(validation_text) if i == 0)
    model = Ultron(len(tokenizer.itos)).to(device)
    if args.resume:
        checkpoint = torch.load(args.resume, map_location=device, weights_only=True)
        if checkpoint['vocabulary'] != tokenizer.itos:
            raise ValueError('Checkpoint vocabulary does not match the current training data.')
        model.load_state_dict(checkpoint['model_state'])
        print(f'Resumed model weights from {args.resume}; optimizer starts fresh.', flush=True)
    optimizer = torch.optim.AdamW(model.parameters(), lr=3e-4)
    print(f'Device: {device}; vocabulary: {len(tokenizer.itos)}; validation unknown characters: {unknown}', flush=True)
    for step in range(args.steps):
        # One identity batch in ten retains the project-specific examples.
        data = identity if step % 10 == 0 else train
        x, y = batch(data, 16, device)
        loss = model(x, y)[1]
        optimizer.zero_grad(set_to_none=True)
        loss.backward()
        torch.nn.utils.clip_grad_norm_(model.parameters(), 1.0)
        optimizer.step()
        if (step + 1) % 500 == 0 or step == 0:
            val = evaluate(model, validation, device)
            print(f'Step {step + 1}/{args.steps} | batch loss {loss.item():.4f} | held-out loss {val:.4f}', flush=True)
    torch.save({'model_state': model.state_dict(), 'vocabulary': tokenizer.itos,
                'training_steps': args.steps, 'resumed_from': str(args.resume) if args.resume else '',
                'validation_loss': val}, args.output)
    print(f'Saved candidate: {args.output}', flush=True)


if __name__ == '__main__':
    main()
