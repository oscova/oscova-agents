// Plays short UI sound cues once, or repeats one until stop(). Kept separate from audioQueue.js
// (TTS playback) because these are tiny feedback sounds with their own enable/volume gating.

const cues = {};        // id -> HTMLAudioElement template, cloned per play so rapid repeats can overlap
let enabled = true;
let volume = 0.35;
let cueEnabled = {};    // id -> bool; a missing id means the cue is enabled
let looping = null;     // the one cue that repeats until stop()

export function configure(options) {
    enabled = options.enabled;
    volume = options.volume;
    cueEnabled = options.cues;
}

export function preload(ids, basePath) {
    for (const id of ids) {
        const audio = new Audio(`${basePath}/${id}.wav`);
        audio.preload = "auto";
        cues[id] = audio;
    }
}

export function play(id, loop = false) {
    if (!enabled || cueEnabled[id] === false) {
        return;
    }
    const node = cues[id].cloneNode();
    node.volume = volume;
    if (loop) {
        stop();
        node.loop = true;
        looping = node;
    }
    // Autoplay policy can reject playback before the first user gesture; that is expected and harmless.
    node.play().catch(() => {});
}

export function stop() {
    looping?.pause();
    looping = null;
}
