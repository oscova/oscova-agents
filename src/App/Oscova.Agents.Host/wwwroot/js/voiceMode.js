import { clear, livePlayback } from "./audioQueue.js";

let current;
let loadedContext;

// A cough dips the current sentence. Only locally confirmed words discard playback.
function duck(session) {
    const gain = session.gain.gain, now = session.context.currentTime;
    gain.cancelScheduledValues(now);
    gain.setValueAtTime(gain.value, now);
    gain.linearRampToValueAtTime(0.22, now + 0.09);
    gain.setValueAtTime(0.22, now + 0.55);
    gain.linearRampToValueAtTime(1, now + 0.85);
}

export async function start(reference, id) {
    stop();
    const session = current = { id, reference };
    try {
        const { context, gain } = await livePlayback();
        if (current !== session) { return false; }
        Object.assign(session, { context, gain });
        if (loadedContext !== context) {
            await context.audioWorklet.addModule("/js/liveVoiceCapture.js");
            loadedContext = context;
        }

        if (current !== session) { return false; }
        const socket = session.socket = new WebSocket(new URL("/api/live-voice/" + id, location.href.replace(/^http/, "ws")));
        socket.binaryType = "arraybuffer";
        await new Promise((resolve, reject) => {
            socket.onopen = resolve;
            socket.onerror = socket.onclose = () => reject(new Error("The Live Voice connection could not open."));
        });

        socket.onclose = () => {
            if (current !== session) { return; }
            stop();
            reference.invokeMethodAsync("OnLiveVoiceDisconnected", id).catch(console.warn);
        };
        socket.onmessage = event => {
            if (current !== session) { return; }
            if (new Uint8Array(event.data)[0] === 1) { duck(session); }
            else { clear(); }
        };

        const mic = await navigator.mediaDevices.getUserMedia({ audio: { channelCount: 1, echoCancellation: true, noiseSuppression: true } });
        // Permission can arrive after Stop or navigation. Release the newly granted microphone immediately.
        if (current !== session) { mic.getTracks().forEach(track => track.stop()); return false; }
        session.mic = mic;
        const worklet = session.worklet = new AudioWorkletNode(context, "live-voice-capture",
            { numberOfInputs: 2, numberOfOutputs: 1, outputChannelCount: [1] });
        session.input = context.createMediaStreamSource(mic);
        session.input.connect(worklet, 0, 0);
        gain.connect(worklet, 0, 1);
        worklet.connect(context.destination);
        worklet.port.onmessage = event => {
            if (socket.readyState !== WebSocket.OPEN) { return; }
            // Once a second of capture is queued, its timing is too old for a live interruption.
            if (socket.bufferedAmount > 1280 * 50) { socket.close(); return; }
            socket.send(event.data);
        };
        return true;
    } catch (error) {
        if (current !== session) { return false; }
        stop();
        throw error;
    }
}

export function stop() {
    const session = current;
    current = null;
    if (!session) { return; }
    session.mic?.getTracks().forEach(track => track.stop());
    session.input?.disconnect();
    if (session.worklet) {
        session.gain.disconnect(session.worklet);
        session.worklet.port.close();
        session.worklet.disconnect();
    }
    if (session.gain) {
        session.gain.gain.cancelScheduledValues(session.context.currentTime);
        session.gain.gain.value = 1;
    }
    session.socket?.close();
}
