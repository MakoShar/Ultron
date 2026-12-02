"""One-request JSON bridge for the Windows companion's scratch model."""
import json
import sys
import torch
from ultron import BLOCK_SIZE, ROOT, Tokenizer, Ultron


def main():
    request = json.loads(sys.stdin.readline())
    message = request['message'].strip()
    if not message:
        raise ValueError('Message is empty.')
    history = request.get('history', '')[-BLOCK_SIZE:]
    torch.set_num_threads(min(4, torch.get_num_threads()))
    checkpoint = torch.load(ROOT / 'smalltalk-extended.pth', map_location='cpu', weights_only=True)
    tokenizer = Tokenizer.from_vocabulary(checkpoint['vocabulary'])
    model = Ultron(len(tokenizer.itos))
    model.load_state_dict(checkpoint['model_state'])
    model.eval()
    prompt = tokenizer.encode(history + 'User: ' + message + '\nAssistant:')
    ids = torch.tensor([prompt], dtype=torch.long)
    generated = model.generate(ids, stop_id=tokenizer.stoi.get('\n'))
    response = tokenizer.decode(generated[0, len(prompt):].tolist()).strip()
    print(json.dumps({'response': response}, ensure_ascii=True), flush=True)


if __name__ == '__main__':
    try:
        main()
    except Exception as error:
        print(json.dumps({'error': str(error)}, ensure_ascii=True), flush=True)
        sys.exit(1)
