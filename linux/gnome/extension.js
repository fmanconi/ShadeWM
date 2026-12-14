import Clutter from 'gi://Clutter';
import GLib from 'gi://GLib';
import GObject from 'gi://GObject';
import Meta from 'gi://Meta';
import * as Main from 'resource:///org/gnome/shell/ui/main.js';
import { Extension } from 'resource:///org/gnome/shell/extensions/extension.js';

const PALETTES = {
    standard:   { open: '#8FD0B0', minimize: '#3898FF', close: '#E03A4E' },
    orbitab:    { open: '#8FD0B0', minimize: '#699E85', close: '#D3E07A' },
    monochrome: { open: '#94A3B8', minimize: '#64748B', close: '#475569' },
    cyberpunk:  { open: '#2EDBFF', minimize: '#AD6BFF', close: '#FF387A' },
    warmamber:  { open: '#F59E0B', minimize: '#FB923C', close: '#DC2626' },
};

function parseHex(hex, fallback) {
    const clean = (hex || fallback || '#8FD0B0').replace('#', '').trim();
    if (clean.length !== 6) return [0.56, 0.82, 0.69];
    const n = parseInt(clean, 16);
    if (Number.isNaN(n)) return [0.56, 0.82, 0.69];
    return [((n >> 16) & 0xff) / 255, ((n >> 8) & 0xff) / 255, (n & 0xff) / 255];
}

const ShadeEffect = GObject.registerClass(
class ShadeEffect extends Clutter.ShaderEffect {
    _init(sourceCode) {
        super._init({ shader_type: Clutter.ShaderType.FRAGMENT_SHADER });
        this.set_shader_source(sourceCode);
    }

    setParams(progress, time, w, h, glow, scale, origin, waveMix) {
        this.set_uniform_value('progress', progress);
        this.set_uniform_value('time', time);
        this.set_uniform_value('winSize', [w, h]);
        this.set_uniform_value('glowColor', glow);
        this.set_uniform_value('hexScale', scale);
        this.set_uniform_value('clickOrigin', origin);
        this.set_uniform_value('waveMix', waveMix);
    }
});

export default class ShadeWMExtension extends Extension {
    enable() {
        this._settings = this.getSettings();
        this._shaders = new Map();
        this._active = new Set();
        this._signals = [];

        const wm = global.window_manager;
        this._signals.push([wm, wm.connect('map', (_, actor) => this._onEvent('open', actor, [-0.5, 0.5]))]);
        this._signals.push([wm, wm.connect('minimize', (_, actor) => this._onEvent('minimize', actor, [1.0, 0.0]))]);
        this._signals.push([wm, wm.connect('unminimize', (_, actor) => this._onEvent('unminimize', actor, [0.5, 0.0]))]);
        this._signals.push([wm, wm.connect('destroy', (_, actor) => this._onEvent('close', actor, [1.0, 0.0]))]);
    }

    disable() {
        for (const [obj, id] of this._signals) obj.disconnect(id);
        this._signals = [];

        for (const item of [...this._active]) item.stop();
        this._active.clear();
        this._shaders.clear();
        this._settings = null;
    }

    _loadShader(name) {
        if (this._shaders.has(name)) return this._shaders.get(name);
        const file = this.dir.get_child('shaders').get_child(`${name}.glsl`);
        const [, bytes] = file.load_contents(null);
        const src = new TextDecoder().decode(bytes);
        this._shaders.set(name, src);
        return src;
    }

    _isCandidate(actor) {
        const win = actor?.meta_window;
        if (!win) return false;
        const type = win.get_window_type();
        return type === Meta.WindowType.NORMAL || type === Meta.WindowType.DIALOG;
    }

    _colorFor(kind) {
        const acc = this._settings.get_string('accessibility');
        if (acc === 'colorblind-safe') {
            if (kind === 'close') return parseHex('#D55E00');
            if (kind === 'open' || kind === 'unminimize') return parseHex('#009E73');
            return parseHex('#56B4E9');
        }
        if (acc === 'high-contrast') {
            if (kind === 'close') return parseHex('#FF4D6D');
            if (kind === 'open' || kind === 'unminimize') return parseHex('#4ADE80');
            return parseHex('#60A5FA');
        }
        const pal = PALETTES[this._settings.get_string('palette')];
        if (pal) {
            if (kind === 'close') return parseHex(pal.close);
            if (kind === 'open' || kind === 'unminimize') return parseHex(pal.open);
            return parseHex(pal.minimize);
        }
        const key = kind === 'close' ? 'close-color' : (kind === 'open' || kind === 'unminimize' ? 'open-color' : 'minimize-color');
        return parseHex(this._settings.get_string(key));
    }

    _onEvent(kind, actor, origin) {
        if (!this._isCandidate(actor)) return;
        const enabled =
            (kind === 'open' && this._settings.get_boolean('enable-open')) ||
            ((kind === 'minimize' || kind === 'unminimize') && this._settings.get_boolean('enable-minimize')) ||
            (kind === 'close' && this._settings.get_boolean('enable-close'));
        if (!enabled) return;

        const theme = this._settings.get_string('theme') || 'hexagon';
        let shaderSrc;
        try { shaderSrc = this._loadShader(theme); }
        catch { return; }

        const acc = this._settings.get_string('accessibility');
        let duration = this._settings.get_int('duration-ms');
        let waveMix = this._settings.get_double('wave-mix');
        if (acc === 'reduced-motion') {
            duration = Math.min(duration, 220);
            waveMix = 0.0;
        }
        const scale = this._settings.get_double('hex-scale');
        const glow = this._colorFor(kind);
        const reverse = (kind === 'open' || kind === 'unminimize');

        // Stop Mutter's built-in actor transitions so ours runs cleanly
        actor.remove_all_transitions();
        const prev = actor.get_effect('shadewm');
        if (prev) actor.remove_effect(prev);

        const effect = new ShadeEffect(shaderSrc);
        actor.add_effect_with_name('shadewm', effect);

        const timeline = new Clutter.Timeline({ duration: Math.max(120, duration) });
        const startUs = GLib.get_monotonic_time();

        const complete = () => {
            if (!this._active.has(entry)) return;
            this._active.delete(entry);
            timeline.stop();
            if (actor.get_effect('shadewm') === effect) actor.remove_effect(effect);
            const wm = Main.wm;
            if (kind === 'open') wm._shellwm?.completed_map(actor);
            else if (kind === 'minimize') wm._shellwm?.completed_minimize(actor);
            else if (kind === 'unminimize') wm._shellwm?.completed_unminimize(actor);
            else if (kind === 'close') wm._shellwm?.completed_destroy(actor);
        };

        const entry = { stop: complete };
        this._active.add(entry);

        timeline.connect('new-frame', () => {
            const t = timeline.get_progress();
            const eased = t * t * (3 - 2 * t) * 0.65 + t * 0.35;
            const p = reverse ? 1.0 - eased : eased;
            const elapsed = (GLib.get_monotonic_time() - startUs) / 1_000_000;
            effect.setParams(p, elapsed, Math.max(1, actor.width), Math.max(1, actor.height), glow, scale, origin, waveMix);
            actor.queue_redraw();
        });
        timeline.connect('completed', complete);
        timeline.start();
    }
}
