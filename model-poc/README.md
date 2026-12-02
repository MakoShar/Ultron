# Ultron attention model POC

A character-level decoder-only Transformer built from scratch in PyTorch. It uses four pre-norm blocks with four causal attention heads, a 128-character context and next-character training. It is separate from the Windows companion.

Install PyTorch with `pip install -r model-poc/requirements.txt`, then run `python model-poc/ultron.py`. The first run trains for 3,000 steps and saves a checkpoint beside the script; later runs load it and start chat. Training on CPU may take time. Use `--steps` to change training length on a fresh checkpoint and `--checkpoint PATH` to select another checkpoint. The dataset can be changed with `--data PATH`.

Run `Ultron.exe` in this folder to launch the terminal chat and roaming desktop mascot. The launcher uses `smalltalk-extended.pth`. You can also launch the mascot directly from `../bin/Ultron.exe`: hover and open the microphone, speak or type a message, then select Send. Listening stops while Ultron generates a reply, which appears in the panel and is spoken if voice feedback is enabled. The model is loaded on each Send, so replies may take time. Right-click the mascot to quit it.

Both launch paths require Python and PyTorch. Keep the `model-poc` and `bin` folders together; the microphone uses `model_bridge.py` and `smalltalk-extended.pth`. The terminal and microphone have separate conversation histories. You can run `python model-poc/ultron.py --checkpoint model-poc/smalltalk-extended.pth` for terminal chat alone.

The tiny example corpus is for demonstrating attention and memorization, not general conversation. It can answer trained examples but may give incorrect relationships for new sentences. This POC has no held-out evaluation or multi-turn memory. A checkpoint checks vocabulary compatibility, but changing the dataset while retaining the same vocabulary still requires a fresh checkpoint to retrain.
