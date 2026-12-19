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
function Refraction(t) {
    const [light, , white] = palette[t];
    const pr = 'url(#prism)';
    return [
        grad('prism', [light, 'fff', 'a477ea', light, white, 'a687ee'], 0.84, 1) +
            grad('ray', ['fff:0', 'fff:.24', 'fff:0'], 1, 0.18) +
            grad('mist', ['210f38:0', '201233:.85', '201233']) +
            grad('violet', ['201233', '231636', '42305d']),
        box(0, 174, 360, 98, 'url(#mist)') +
            box(0, 271, 360, 244, 'url(#violet)') +
            box(20, 216, 320, 273, 'ddc6ff', 26, white, 1, 0.16) +
            box(21, 217, 318, 271, 'none', 25, pr, 1.35, 0.86) +
            p('M4 403Q25 482 174 513H0Z', pr, 'none', 0, 0.47) +
            p('M310 1Q359 28 357 104L360 0Z', pr) +
            p('M-5 196L105 0H170L-5 295Z', 'url(#ray)', 'none', 0, 0.56) +
            box(2, 2, 356, 508, 'none', 33, pr, 4) +
            l('M32 2H154M358 334V474', white, 1.8) +
            star(327, 9, 9, 'fff') +
            star(22, 253, 10, 'fff') +
            star(264, 488, 9, 'fff') +
            '<text x="180" y="282" font-size="9" text-anchor="middle" font-family="Consolas" letter-spacing="5" fill="#' +
            light +
            '">SUNQIAN</text>' +
            l('M45 429H315', light, 1, 0.8) +
            marks(t, 180, 457, 19, 7) +
            mirror(l('M34 311V449Q34 476 61 476H108', light, 1.3, t >= 2 ? 0.8 : 0)) +
            (t === 3 ? mirror(star(107, 476, 5, white) + star(34, 310, 4, light)) : ''),
        34,
    ];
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
