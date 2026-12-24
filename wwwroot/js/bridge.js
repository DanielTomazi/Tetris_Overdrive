// Ponte fina entre o navegador e o C#. Nenhuma regra do jogo mora aqui.

const colors = new Map();
const css = (rgb) => {
    let value = colors.get(rgb);
    if (!value) colors.set(rgb, value = '#' + rgb.toString(16).padStart(6, '0'));
    return value;
};

export async function start() {
    const runtime = await globalThis.getDotnetRuntime(0);
    const game = (await runtime.getAssemblyExports('Tetris.dll')).Tetris.Game.Bridge;

    let last = 0;
    const frame = (now) => {
        const dt = Math.min((now - last) / 1000, 0.1);
        last = now;
        game.OnFrame(dt);
        requestAnimationFrame(frame);
    };
    requestAnimationFrame(frame);

    const key = (event, down) => {
        if (event.repeat && down) {
            if (event.code === 'Space' || event.code.startsWith('Arrow')) event.preventDefault();
            return;
        }
        if (event.ctrlKey && event.code !== 'ControlLeft' && event.code !== 'ControlRight') return;
        if (game.OnKey(event.code, down)) {
            event.preventDefault();
            document.activeElement?.blur();
        }
    };
    addEventListener('keydown', (e) => { unlockAudio(); key(e, true); });
    addEventListener('keyup', (e) => key(e, false));
    addEventListener('blur', () => game.OnBlur());
    document.addEventListener('visibilitychange', () => { if (document.hidden) game.OnBlur(); });
    document.addEventListener('contextmenu', (e) => {
        if (e.target.closest('[data-gesture], .controls')) e.preventDefault();
    });

    let active = null;
    const point = (phase, e) => game.OnPointer(phase, e.clientX / active.cell, e.clientY / active.cell, e.timeStamp / 1000);
    addEventListener('pointerdown', (e) => {
        unlockAudio();
        const area = e.target.closest('[data-gesture]');
        if (!area || active || e.pointerType === 'mouse') return;
        active = { id: e.pointerId, cell: area.clientWidth / 10 };
        point(0, e);
    });
    addEventListener('pointermove', (e) => { if (active?.id === e.pointerId) point(1, e); });
    const end = (e) => {
        if (active?.id !== e.pointerId) return;
        point(2, e);
        active = null;
    };
    addEventListener('pointerup', end);
    addEventListener('pointercancel', end);
}

// Lista de comandos: [operação, cor, opacidade, ...parâmetros].
export function draw(id, width, height, view) {
    const canvas = document.getElementById(id);
    if (!canvas || !canvas.clientWidth) return;
    const ratio = Math.min(devicePixelRatio || 1, 2);
    const w = Math.round(canvas.clientWidth * ratio);
    const h = Math.round(canvas.clientHeight * ratio);
    if (canvas.width !== w || canvas.height !== h) {
        canvas.width = w;
        canvas.height = h;
    }
    const c = canvas.getContext('2d');
    c.setTransform(1, 0, 0, 1, 0, 0);
    c.clearRect(0, 0, w, h);
    c.scale(w / width, h / height);

    const d = view.slice();
    for (let i = 0; i < d.length;) {
        const op = d[i];
        c.fillStyle = c.strokeStyle = css(d[i + 1]);
        c.globalAlpha = d[i + 2];
        i += 3;
        switch (op) {
            case 0: // retângulo: x, y, largura, altura
                c.fillRect(d[i], d[i + 1], d[i + 2], d[i + 3]);
                i += 4;
                break;
            case 1: // fatia de círculo: cx, cy, raio, início, fim
                c.beginPath();
                c.moveTo(d[i], d[i + 1]);
                c.arc(d[i], d[i + 1], d[i + 2], d[i + 3], d[i + 4]);
                c.fill();
                i += 5;
                break;
            case 2: { // polígono: quantidade, x, y, x, y...
                const n = d[i++];
                c.beginPath();
                for (let k = 0; k < n; k++, i += 2) c.lineTo(d[i], d[i + 1]);
                c.fill();
                break;
            }
            case 3: // contorno: x, y, largura, altura, espessura
                c.lineWidth = d[i + 4];
                c.strokeRect(d[i], d[i + 1], d[i + 2], d[i + 3]);
                i += 5;
                break;
            case 4: // deslocamento da câmera: x, y
                c.translate(d[i], d[i + 1]);
                i += 2;
                break;
        }
    }
    c.globalAlpha = 1;
}

let audio;
function unlockAudio() {
    audio ??= new AudioContext();
    if (audio.state === 'suspended') audio.resume();
}

function envelope(volume, at, duration) {
    const gain = audio.createGain();
    gain.gain.setValueAtTime(0.0001, at);
    gain.gain.linearRampToValueAtTime(volume, at + 0.008);
    gain.gain.exponentialRampToValueAtTime(0.0001, at + duration);
    gain.connect(audio.destination);
    return gain;
}

export function tone(frequency, duration, volume, wave, delay, glide) {
    if (audio?.state !== 'running') return;
    const at = audio.currentTime + delay;
    const osc = audio.createOscillator();
    osc.type = wave;
    osc.frequency.setValueAtTime(frequency, at);
    if (glide) osc.frequency.exponentialRampToValueAtTime(glide, at + duration);
    osc.connect(envelope(volume, at, duration));
    osc.start(at);
    osc.stop(at + duration + 0.02);
}

export function noise(duration, volume, cutoff) {
    if (audio?.state !== 'running') return;
    const buffer = audio.createBuffer(1, audio.sampleRate * duration, audio.sampleRate);
    const data = buffer.getChannelData(0);
    for (let i = 0; i < data.length; i++) data[i] = Math.random() * 2 - 1;
    const source = audio.createBufferSource();
    source.buffer = buffer;
    const filter = audio.createBiquadFilter();
    filter.frequency.value = cutoff;
    source.connect(filter).connect(envelope(volume, audio.currentTime, duration));
    source.start();
}

export const vibrate = (ms) => { navigator.vibrate?.(ms); };

// Navegação privada pode bloquear o armazenamento: o jogo segue sem salvar.
export function load(key) {
    try { return localStorage.getItem(key); } catch { return null; }
}
export function save(key, value) {
    try { localStorage.setItem(key, value); } catch { }
}

export function setTheme(theme) {
    document.documentElement.dataset.theme = theme;
    const color = getComputedStyle(document.documentElement).getPropertyValue('--page').trim();
    document.querySelector('meta[name=theme-color]').content = color;
}
