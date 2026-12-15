/**
 * Guards of the dark theme (spec 009, plan D6). jsdom evaluates neither SCSS nor media queries,
 * so the specs read the source files.
 */
import { readdirSync, readFileSync } from 'node:fs';
import { relative, resolve } from 'node:path';

type Rgba = [number, number, number, number];

const SOURCE_ROOT = resolve(process.cwd(), 'src');
const DARK_MEDIA_QUERY = '@media (prefers-color-scheme: dark)';
/** What Bootstrap gives `--bs-body-bg` in its dark colour mode. */
const BOOTSTRAP_DARK_BODY_BG = '#212529';
const NAMED_COLORS: Record<string, string> = {
    white: '#fff',
    black: '#000',
    red: '#f00',
};
const TEXT_RATIO = 4.5;
const ICON_RATIO = 3;

const readSource = (path: string): string =>
    readFileSync(resolve(SOURCE_ROOT, path), 'utf8');

/** The call screens and the image viewer are dark in both themes (spec 009, FR-006). */
const ALWAYS_DARK = [
    'video-call.component.scss',
    'incoming-call.component.scss',
    'ongoing-call-panel.component.scss',
    'image-viewer.component.scss',
];
const THEME_FILE = 'app/shared-styles/_theme.scss';
const COLOR_LITERAL =
    /#[0-9a-fA-F]{3,8}\b|\b(?:rgba?|hsla?)\(|:[^;{}]*(?<![-\w$])(?:white|black|red|green|blue|yellow|gr[ae]y)(?![-\w])/g;

/** Every stylesheet except the theme file, as paths relative to the source folder. */
const listStylesheets = (): string[] =>
    readdirSync(SOURCE_ROOT, { recursive: true, encoding: 'utf8' })
        .filter((path) => path.endsWith('.scss'))
        .map((path) =>
            relative(SOURCE_ROOT, resolve(SOURCE_ROOT, path)).replaceAll(
                '\\',
                '/',
            ),
        )
        .filter((path) => path !== THEME_FILE);

const readWithoutComments = (path: string): string =>
    readSource(path).replace(/\/\*[\s\S]*?\*\/|(?<!:)\/\/.*$/gm, '');

const readTokens = (scss: string): Map<string, string> =>
    new Map(
        [...scss.matchAll(/(--lt-[\w-]+):\s*([^;]+);/g)].map((match) => [
            match[1],
            match[2].trim(),
        ]),
    );

const readThemes = (): {
    light: Map<string, string>;
    dark: Map<string, string>;
} => {
    const [light, dark = ''] = readSource(
        'app/shared-styles/_theme.scss',
    ).split(DARK_MEDIA_QUERY);

    return { light: readTokens(light), dark: readTokens(dark) };
};

const parseColor = (value: string): Rgba => {
    if (value === 'var(--bs-body-bg)') {
        return parseColor(BOOTSTRAP_DARK_BODY_BG);
    }

    const color = NAMED_COLORS[value] ?? value;

    if (color.startsWith('#')) {
        const hex = color.slice(1);
        const full =
            hex.length === 3 ? [...hex].map((c) => c + c).join('') : hex;
        const channel = (index: number): number =>
            parseInt(full.slice(index * 2, index * 2 + 2), 16);

        return [channel(0), channel(1), channel(2), 1];
    }

    const parts = color.match(/[\d.]+%?/g);

    if (!color.startsWith('rgb') || !parts) {
        throw new Error(`Unsupported colour: ${value}`);
    }

    const [red, green, blue, alpha = '1'] = parts;

    return [
        Number(red),
        Number(green),
        Number(blue),
        alpha.endsWith('%') ? parseFloat(alpha) / 100 : Number(alpha),
    ];
};

/** Paints a translucent colour over an opaque one. */
const blend = (top: Rgba, bottom: Rgba): Rgba => {
    const mix = (index: 0 | 1 | 2): number =>
        top[index] * top[3] + bottom[index] * (1 - top[3]);

    return [mix(0), mix(1), mix(2), 1];
};

const luminance = ([red, green, blue]: Rgba): number => {
    const linear = (channel: number): number => {
        const share = channel / 255;

        return share <= 0.04045
            ? share / 12.92
            : ((share + 0.055) / 1.055) ** 2.4;
    };

    return (
        0.2126 * linear(red) + 0.7152 * linear(green) + 0.0722 * linear(blue)
    );
};

const contrast = (first: Rgba, second: Rgba): number => {
    const [high, low] = [luminance(first), luminance(second)].sort(
        (a, b) => b - a,
    );

    return (high + 0.05) / (low + 0.05);
};

describe('Theme', () => {
    describe('color-scheme', () => {
        it('should declare both light and dark in index.html', () => {
            expect(readSource('index.html')).toContain(
                '<meta name="color-scheme" content="light dark" />',
            );
        });
    });

    describe('Bootstrap', () => {
        it('should be configured with the media query colour mode', () => {
            expect(readSource('app/shared-styles/_bootstrap.scss')).toContain(
                '$color-mode-type: media-query',
            );
        });

        // Both emit a global copy of Bootstrap, so a copy in the default mode would override the dark variables.
        it.each(['styles.scss', 'app/app.component.scss'])(
            'should be imported by %s only through the configured partial',
            (path) => {
                const scss = readSource(path);

                expect(scss).not.toContain('bootstrap/scss/bootstrap');
                expect(scss).toMatch(/@use "[\w./-]*shared-styles\/bootstrap"/);
            },
        );
    });

    describe('tokens', () => {
        it('should be the same in light and dark', () => {
            const { light, dark } = readThemes();

            expect(light.size).toBeGreaterThan(0);
            expect([...dark.keys()].sort()).toEqual([...light.keys()].sort());
        });
    });

    describe('stylesheets', () => {
        it('should use only defined tokens', () => {
            const { light } = readThemes();

            const undefinedTokens = listStylesheets().flatMap((path) =>
                [...readSource(path).matchAll(/var\((--lt-[\w-]+)/g)]
                    .filter((match) => !light.has(match[1]))
                    .map((match) => `${path}: ${match[1]}`),
            );

            expect(undefinedTokens).toEqual([]);
        });

        it('should leave colours to the theme file', () => {
            const literals = listStylesheets()
                .filter(
                    (path) => !ALWAYS_DARK.some((file) => path.endsWith(file)),
                )
                .flatMap((path) =>
                    [...readWithoutComments(path).matchAll(COLOR_LITERAL)].map(
                        (match) => `${path}: ${match[0]}`,
                    ),
                );

            expect(literals).toEqual([]);
        });
    });

    describe('dark outline button', () => {
        // Component copies of Bootstrap use `.btn-outline-primary[_ngcontent]`, so the rule must outrank them.
        const RULE =
            /:root \.btn\.btn-outline-primary\s*\{[^}]*--bs-btn-color:\s*(#[0-9a-f]{6});[^}]*\}/;

        it('should be readable on the surface and outrank component styles', () => {
            const [, dark] = readSource(THEME_FILE).split(DARK_MEDIA_QUERY);
            const color = RULE.exec(dark)?.[1];

            expect(color).toBeDefined();
            expect(
                contrast(
                    parseColor(color as string),
                    parseColor(BOOTSTRAP_DARK_BODY_BG),
                ),
            ).toBeGreaterThanOrEqual(TEXT_RATIO);
        });
    });

    describe('dark contrast', () => {
        const SURFACE = '--lt-surface';

        // Backgrounds are listed bottom up, so translucent layers can be painted over the surface.
        it.each([
            ['--lt-text', [SURFACE], TEXT_RATIO],
            ['--lt-text', [SURFACE, '--lt-hover'], TEXT_RATIO],
            ['--lt-text', [SURFACE, '--lt-selected'], TEXT_RATIO],
            ['--lt-text', [SURFACE, '--lt-panel-tint'], TEXT_RATIO],
            ['--lt-text', ['--lt-bubble-bg'], TEXT_RATIO],
            ['--lt-text', ['--lt-control-bg'], TEXT_RATIO],
            ['--lt-text', ['--lt-header-from'], TEXT_RATIO],
            ['--lt-text', ['--lt-header-to'], TEXT_RATIO],
            ['--lt-badge-text', ['--lt-badge-bg'], TEXT_RATIO],
            ['--lt-icon', [SURFACE], ICON_RATIO],
            ['--lt-icon-disabled', [SURFACE], ICON_RATIO],
            ['--lt-accent', [SURFACE], ICON_RATIO],
            ['--lt-error-icon', [SURFACE], ICON_RATIO],
            ['--lt-empty-icon', [SURFACE], ICON_RATIO],
        ])('%s on %j should reach %d:1', (foreground, layers, ratio) => {
            const { dark } = readThemes();
            const color = (token: string): Rgba => {
                const value = dark.get(token);

                if (!value) {
                    throw new Error(`Missing dark token: ${token}`);
                }

                return parseColor(value);
            };

            const background = layers
                .slice(1)
                .reduce(
                    (below, token) => blend(color(token), below),
                    color(layers[0]),
                );

            expect(
                contrast(blend(color(foreground), background), background),
            ).toBeGreaterThanOrEqual(ratio);
        });
    });
});
