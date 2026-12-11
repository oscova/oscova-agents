// Each message pairs 20 ms of microphone input with the same 20 ms of post-gain browser playback.
class LiveVoiceCapture extends AudioWorkletProcessor {
    constructor() {
        super();
        this.frame = new Int16Array(640);
        this.used = 0;
    }

    process(inputs, outputs) {
        const mic = inputs[0][0], playback = inputs[1][0];
        for (let i = 0; i < outputs[0][0].length; i++) {
            this.frame[this.used] = Math.round(Math.max(-1, Math.min(1, mic?.[i] ?? 0)) * 32767);
            this.frame[320 + this.used] = Math.round(Math.max(-1, Math.min(1, playback?.[i] ?? 0)) * 32767);
            if (++this.used === 320) {
                this.port.postMessage(this.frame.buffer, [this.frame.buffer]);
                this.frame = new Int16Array(640);
                this.used = 0;
            }
        }
        return true;
    }
}

registerProcessor("live-voice-capture", LiveVoiceCapture);
