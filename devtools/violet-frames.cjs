// Transparent overlays for the three in-game layouts. The game draws all live labels.
// Run with Node + sharp from the repository root.
const path = require('node:path');
const sharp = require('sharp');
const {
    drawing: { at, box, dot, grad, group, l, mirror, p, pt, repeat, ring, rng, star },
} = require('./card-studies/plates.cjs');
const output = path.resolve(__dirname, '../Presentation/CardFrames');
const levels = ['Basic', 'Common', 'Uncommon', 'Rare'];
// Frosted lilac, moon silver, aquamarine and warm gold.
const palette = [
    ['c599ea', '81649e', 'eddafa'],
    ['e4dfef', '908ba7', 'ffffff'],
    ['76e2e6', '4182b1', 'daffff'],
    ['ffc666', 'ae6932', 'fff0c1'],
];
const rim = 'url(#rim)';
function marks(t, x, y, step, r) {
    return repeat(t + 1, (i) => star(x + (i - t / 2) * step, y, r, palette[t][0]));
}
// Echo the inline EnergyIcon's two finials, swept spout and three feet.
// The open bowl surrounds the live cost at x=297 in CardFaceLayout.
function glassCup(t) {
    const [light, , white] = palette[t];
    const bowl =
        'M-32 438Q-29 428 -17 432C-4 437 4 445 29 426' +
        'C27 437 17 444 16 454L15 463Q14 471 0 471Q-14 471 -15 463L-16 454Q-18 440 -32 438Z';
    return at(
        297,
        0,
        l('M-12 468L-17 481L-8 470M-2 471L0 483L2 471M9 470L17 481L12 468', light, 1.6) +
            l('M-9 436V428M3 440V430', white, 1.8) +
            star(-9, 427, 3.8, light) +
            star(3, 429, 3.6, light) +
            p(bowl, 'url(#cupGlass)', 'url(#cupEdge)', 1.9) +
            l('M-31 437C-15 429 -5 455 27 430', white, 1.1, 0.66) +
            l('M-15 462L-10 464M10 464L15 462', light, 1.35, 0.85),
    );
}
function Refraction(t) {
    const [light, , white] = palette[t];
    const spectrum = ['9161ff', '8fb9ff', '7777fa', 'f67f94'][t];
    const edge = 'url(#prism)',
        glint = 'url(#sheen)';
    const glow = (x, y, rx, ry, k = 1) =>
        at(x, y, '<ellipse rx="' + rx + '" ry="' + ry + '" fill="url(#bloom)" opacity="' + k + '"/>');
    const flare = (x, y, k) => glow(x, y, k * 3, k * 2, 0.63) + star(x, y, k, 'fff');
    const defs =
        grad('prism', [light, white, spectrum, white, light, 'ab89eb', white, light], 0.81, 0.96) +
        grad('sheen', [light + ':0', white + ':.94', light + ':.11'], 1, 0.18) +
        grad('chroma', [spectrum + ':0', spectrum + ':.7', light, white, light + ':.04'], 0.93, 0.4) +
        grad('line', [light + ':.04', light + ':.75', white + ':.76', light + ':.3'], 1, 0) +
        grad('mist', ['180f2a:0', '1f123c:.48', '180f2a:.94', '180f2a']) +
        grad('violet', ['180f2a', '1e112e', '38204c']) +
        grad('panel', ['dec5ff:.235', '9376d6:.15', 'a587df:.1', 'ece0ff:.17'], 0.13, 1) +
        grad(
            'hairline',
            [white + ':.92', light + ':.61', spectrum + ':.32', light + ':.54', white + ':.85'],
            0.42,
            0.86,
        ) +
        grad('cupEdge', [white, light, 'e5cfff', white, light], 0.86, 1) +
        grad('cupGlass', [white + ':.21', '332348:.16', light + ':.13'], 0.92, 0.35) +
        '<radialGradient id="bloom"><stop stop-color="#' +
        white +
        '" stop-opacity=".9"/><stop offset=".26" stop-color="#' +
        light +
        '" stop-opacity=".5"/><stop offset="1" stop-color="#' +
        spectrum +
        '" stop-opacity="0"/></radialGradient>';
    const base =
        box(0, 160, 360, 114, 'url(#mist)') +
        box(0, 273, 360, 246, 'url(#violet)') +
        glow(0, 518, 203, 198, 0.29) +
        glow(360, 238, 123, 212, 0.14);
    // The swept bottom-left corner follows the glass edge past the type label.
    const panel =
        p(
            'M17 240A25 25 0 0 1 42 215H318A25 25 0 0 1 343 240V468A25 25 0 0 1 318 493H103C44 493 17 470 17 410Z',
            'url(#panel)',
            'url(#hairline)',
            1.35,
        ) +
        l('M17 306V240A25 25 0 0 1 42 215H142', glint, 1.25) +
        l('M219 493H318A25 25 0 0 0 343 468V412', glint, 1.25);
    const label =
        '<text x="182" y="281" font-size="8.5" text-anchor="middle" font-family="Consolas" letter-spacing="5" fill="#' +
        light +
        '">SUNQIAN</text>' +
        mirror(p('M70 278L132 277.4V278.6Z', light, 'none', 0, 0.49) + star(134, 278, 2.25, light)) +
        p('M34 429Q120 428 253 428.5V429.5Q120 430 34 429', 'url(#line)') +
        star(254, 429, 3.8, light) +
        marks(t, 180, 457, 18, 6.5) +
        glassCup(t);
    const border =
        box(1.5, 1.5, 357, 509, 'none', 32.5, edge, 3) +
        box(3.75, 3.75, 352.5, 504.5, 'none', 30.25, '211332', 1.5, 0.61) +
        box(5, 5, 350, 502, 'none', 29, 'url(#hairline)', 0.9, 0.57);
    // Only the fine bevels repeat. The luminous corners have different proportions.
    const across = (s) => s + at(360, 512, s, 180);
    const bevel = across(
        p('M2 126L2 34Q2 2 34 2H125Q73 5 37 6Q6 7 5 39Z', 'url(#chroma)', 'none', 0, 0.58) +
            l('M2 78V34A32 32 0 0 1 34 2H84', glint, 1.15, 0.97),
    );
    // A short, faceted glint over the illustration trails down the right edge.
    const upper =
        p('M259 2C307 6 332 27 358 53V33Q358 2 327 2Z', edge, 'none', 0, 0.64) +
        p('M294 2Q349 19 357 118L358 48Q339 5 316 2Z', 'url(#chroma)', 'none', 0, 0.76) +
        p('M275 2Q329 11 358 58Q325 14 275 2Z', white, 'none', 0, 0.86) +
        l('M294 2Q307 14 336 20Q354 52 358 111', white, 1.12, 0.89) +
        glow(336, 20, 42, 36, 0.51) +
        flare(336, 20, 8);
    // A wider, softer reflection sweeps along the bottom past the type label.
    const lower =
        p('M2 421C13 475 83 501 180 510H33Q2 510 2 479Z', edge, 'none', 0, 0.51) +
        p('M2 441Q34 489 155 510H92Q19 490 2 441Z', 'url(#chroma)', 'none', 0, 0.77) +
        p('M3 443C29 483 76 499 149 510C77 502 27 486 3 443Z', white, 'none', 0, 0.84) +
        l('M3 405Q8 458 31 490Q59 504 114 510', white, 1.1, 0.84) +
        glow(31, 490, 63, 45, 0.59) +
        flare(31, 490, 8);
    const accent = (t >= 2 ? star(315, 12, 3.3, white) : '') + (t === 3 ? star(64, 502, 3.8, white) : '');
    return [defs, base + upper + lower + accent + panel + label + bevel + border + flare(17, 245, 7), 34];
}

function Ink(t) {
    const random = rng(2192),
        paper = 'f7efdf',
        [light, , white] = palette[t];
    const swipe = at(
        -5,
        269,
        repeat(155, () => {
            const y = 57 * (random() - 0.5),
                start = random() * 62,
                end = 370 - random() * 54;
            return p(
                `M${start} ${y}Q147 ${y + 3} ${end} ${y - random() * 5} Q129 ${y + 10} ${start} ${y}`,
                paper,
                'none',
                0,
                0.4 + random() * 0.6,
            );
        }),
        -3.3,
    );
    const rocks = (x, y, q, c) =>
        at(
            x,
            y,
            repeat(3, (k) => {
                let d = 'M0 0';
                for (let j = 0; j <= 286; j += 2)
                    d +=
                        'L' +
                        pt(
                            j,
                            k * 21 + j * 0.28 + Math.sin(j * 0.054 + k) * 13 + Math.sin(j * 0.14) * 5 + random() * 8,
                        );
                return p(d + 'V155H0Z', c, 'none', 0, [0.15, 0.32, 0.78][k]);
            }),
            0,
            q,
        );
    const birds = repeat(3 + t, (i) =>
        at(
            244 + i * 14,
            447 - i * 5 + random() * 7,
            p('M-8 -5Q-3 -5 0 0Q4 -5 9 -4Q4 -4 0 3Q-4 -3 -8 -5Z', white),
            -13,
            1 - i * 0.07,
        ),
    );
    return [
        grad('ink', ['20152d', '251933', '3b2656']),
        box(0, 254, 360, 260, 'url(#ink)') +
            swipe +
            dot(251, 470, 23, t === 3 ? 'ffa455' : 'e76c65') +
            rocks(-3, 432, 0.8, 'af9dc8') +
            group('translate(360 0) scale(-1 1)', rocks(-5, 433, 1, light)) +
            birds +
            marks(t, 172, 452, 17, 6) +
            box(0, 0, 360, 512, 'none', 13, light, 3, 0.65) +
            dot(40, 266, 22, 'ac283f', paper, 1) +
            box(290, 230, 39, 44, 'ac283f', 3) +
            box(292, 232, 35, 40, 'none', 2, paper, 0.8) +
            (t >= 2 ? ring(251, 470, 26, light, 1.2, 0.85) : '') +
            (t === 3 ? ring(251, 470, 30, light, 0.8, 0.64) : ''),
        13,
    ];
}

function Astrolabe(t) {
    const [metal, , white] = palette[t],
        random = rng(592);
    const arc = 'M-2 169Q180 319 362 169';
    const dial = at(
        180,
        -49,
        ring(0, 0, 303, rim, 1.8) +
            ring(0, 0, 291, metal, 0.8) +
            repeat(53, (i) =>
                at(
                    0,
                    0,
                    l(`M0 302v-${i % 6 === 2 ? 11 : i % 3 === 2 ? 7 : 3}`, metal, i % 6 === 2 ? 1.6 : 0.8),
                    (i - 26) * 1.5,
                ),
            ),
    );
    const moons = repeat(7, (i) =>
        at(
            180 + (i - 3) * 25,
            277,
            ring(0, 0, 6, metal, 1.1) +
                (i === 3
                    ? dot(0, 0, 6, white)
                    : p(`M0 -6 A6 6 0 0 1 0 6 Q${(Math.abs(i - 3) - 2) * 10} 0 0 -6`, metal)),
            i > 3 ? 180 : 0,
        ),
    );
    const compass = at(
        180,
        237,
        ring(0, 0, 22, metal, 1) +
            repeat(8, (i) => at(0, 0, p('M-6 -6L0 -31L6 -6Z', rim), i * 45, i % 2 ? 0.78 : 1)) +
            dot(0, 0, 17, '1a1027', metal, 1.5),
        0,
        1.15,
    );
    return [
        grad('ether', ['48266b', '301b4d', '150e28']),
        p(arc + 'V515H-2Z', 'url(#ether)') +
            repeat(160, (i) =>
                dot(
                    random() * 360,
                    252 + random() * 260,
                    0.23 + random() ** 4 * 1.2,
                    i % 2 ? white : metal,
                    'none',
                    0,
                    random() * 0.68,
                ),
            ) +
            mirror(l('M12 342V403Q12 498 112 498H145', rim, 1.2)) +
            l(arc, rim, 2) +
            dial +
            compass +
            moons +
            mirror(l('M36 277H82M79 473H134', metal, 0.9) + star(36, 277, 5, white) + star(79, 473, 4, metal)) +
            box(6, 6, 348, 500, 'none', 11, rim, 1.7) +
            (t >= 2 ? mirror(l('M7 54Q11 12 58 7', metal, 1.4) + star(17, 17, 7, white)) : '') +
            (t === 3
                ? mirror(l('M8 78Q14 17 79 9', metal, 1) + star(12, 42, 4, metal) + star(43, 12, 4, metal))
                : '') +
            marks(t, 180, 497, 14, 5.5),
        13,
    ];
}

(async () => {
    for (const draw of [Refraction, Ink, Astrolabe]) {
        for (const [tier, name] of levels.entries()) {
            const [defs, content, r] = draw(tier),
                [light, dark, white] = palette[tier];
            const svg = `<svg width="900" height="1266" viewBox="0 0 360 512" preserveAspectRatio="none" xmlns="http://www.w3.org/2000/svg">
                <defs>${defs}${grad('rim', [dark, white, light, dark, white, light], 1, 0.6)}
                <clipPath id="trim">${box(0, 0, 360, 512, 'fff', r)}</clipPath></defs>
                <g clip-path="url(#trim)">${content}</g></svg>`;
            await sharp(Buffer.from(svg))
                .png()
                .toFile(path.join(output, draw.name + '.' + name + '.png'));
        }
    }
})();
