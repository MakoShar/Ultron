"""Convert downloaded Blended Skill Talk parquet files into conversation text."""
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parent
sys.path.insert(0, str(ROOT / '.dataset-deps'))
import pyarrow.parquet as pq


def convert(split):
    rows = pq.read_table(ROOT / f'bst-{split}.parquet').to_pylist()
    conversations = []
    pairs = 0
    for row in rows:
        free, guided = row['free_messages'], row['guided_messages']
        if len(free) != len(guided):
            raise ValueError('Mismatched conversation turns')
        turns = []
        for user, assistant in zip(free, guided):
            user = ' '.join(user.split())
            assistant = ' '.join(assistant.split())
            if user and assistant:
                turns.append(f'User: {user}\nAssistant: {assistant}')
                pairs += 1
        if turns:
            conversations.append('\n'.join(turns))
    destination = ROOT / f'smalltalk-{split}.txt'
    destination.write_text('\n\n'.join(conversations) + '\n', encoding='utf-8')
    print(f'{split}: {len(conversations)} conversations, {pairs} pairs, {destination.stat().st_size} bytes')


if __name__ == '__main__':
    convert('train')
    convert('validation')
