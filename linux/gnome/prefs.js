import Adw from 'gi://Adw';
import Gio from 'gi://Gio';
import Gtk from 'gi://Gtk';
import { ExtensionPreferences } from 'resource:///org/gnome/Shell/Extensions/js/extensions/prefs.js';

const THEMES = [
    ['hexagon', 'Hexagon (2-layer wave)'],
    ['pixelate', 'Pixelate (Mosaic)'],
    ['iris', 'Iris (Radial wipe)'],
    ['glitch', 'Glitch (CRT signal)'],
];

const PALETTES = [
    ['standard', 'Standard (Green / Blue / Red)'],
    ['orbitab', 'Orbita B (Forest & Mint)'],
    ['monochrome', 'Monochrome (Neutral)'],
    ['cyberpunk', 'Cyberpunk (Cyan / Violet / Magenta)'],
    ['warmamber', 'Warm Amber & Terracotta'],
    ['custom', 'Custom'],
];

const ACCESSIBILITY = [
    ['normal', 'Normal'],
    ['high-contrast', 'High Contrast'],
    ['colorblind-safe', 'ColorBlind-Safe (Okabe-Ito)'],
    ['reduced-motion', 'Reduced Motion (<= 220 ms, no wave)'],
];

export default class ShadeWMPreferences extends ExtensionPreferences {
    fillPreferencesWindow(window) {
        const settings = this.getSettings();
        window.set_default_size(520, 580);

        const page = new Adw.PreferencesPage({ title: 'ShadeWM Studio', icon_name: 'preferences-desktop-effects-symbolic' });
        window.add(page);

        const grpTrans = new Adw.PreferencesGroup({ title: 'Transitions' });
        page.add(grpTrans);

        grpTrans.add(this._comboRow('Theme', THEMES, settings, 'theme'));
        grpTrans.add(this._switchRow('Animate Open', settings, 'enable-open'));
        grpTrans.add(this._switchRow('Animate Minimize / Unminimize', settings, 'enable-minimize'));
        grpTrans.add(this._switchRow('Animate Close', settings, 'enable-close'));

        const grpColor = new Adw.PreferencesGroup({ title: 'Palette & Accessibility' });
        page.add(grpColor);

        grpColor.add(this._comboRow('Color Palette', PALETTES, settings, 'palette'));
        grpColor.add(this._comboRow('Accessibility Mode', ACCESSIBILITY, settings, 'accessibility'));

        const grpGeo = new Adw.PreferencesGroup({ title: 'Geometry & Timing' });
        page.add(grpGeo);

        const scaleRow = new Adw.SpinRow({
            title: 'Cell Scale',
            adjustment: new Gtk.Adjustment({ lower: 6, upper: 30, step_increment: 1, value: settings.get_double('hex-scale') }),
        });
        settings.bind('hex-scale', scaleRow, 'value', Gio.SettingsBindFlags.DEFAULT);
        grpGeo.add(scaleRow);

        const durRow = new Adw.SpinRow({
            title: 'Duration (ms)',
            adjustment: new Gtk.Adjustment({ lower: 150, upper: 1500, step_increment: 50, value: settings.get_int('duration-ms') }),
        });
        settings.bind('duration-ms', durRow, 'value', Gio.SettingsBindFlags.DEFAULT);
        grpGeo.add(durRow);

        grpGeo.add(this._switchRow('Directional Wave', settings, 'wave-mix', true));
    }

    _switchRow(title, settings, key, isDouble = false) {
        const row = new Adw.SwitchRow({ title });
        if (isDouble) {
            row.active = settings.get_double(key) > 0;
            row.connect('notify::active', () => settings.set_double(key, row.active ? 1.0 : 0.0));
        } else {
            settings.bind(key, row, 'active', Gio.SettingsBindFlags.DEFAULT);
        }
        return row;
    }

    _comboRow(title, options, settings, key) {
        const model = new Gtk.StringList();
        for (const [, label] of options) model.append(label);
        const row = new Adw.ComboRow({ title, model });
        const cur = settings.get_string(key);
        const idx = Math.max(0, options.findIndex(([id]) => id === cur));
        row.selected = idx;
        row.connect('notify::selected', () => {
            const picked = options[row.selected];
            if (picked) settings.set_string(key, picked[0]);
        });
        return row;
    }
}
