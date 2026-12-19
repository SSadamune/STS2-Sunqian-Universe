// Transparent overlays for the three in-game layouts. The game draws all live labels.
// Run with Node + sharp from the repository root.
const path = require('node:path');
const sharp = require('sharp');
const {
    drawing: { at, box, dot, grad, l, mirror, p, pt, repeat, ring, rng, star },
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

// A narrow ink landscape below the last line of rules text (y = 430).
function postRoad() {
    const random = rng(307),
        wash = 'c3b3d9',
        ink = '1d152e',
        pine = '352846';
    // Successive translucent ridges let the paper show through between the pines.
    const ridge = (y, phase, color, opacity) => {
        const points = repeat(183, (i) => {
            const x = i * 2;
            const h = 5 * Math.sin(x / 19 + phase) + 2 * Math.sin(x / 6) + 4 * random();
            return 'L' + pt(x, y + h);
        });
        return p('M-2 512' + points + 'V512Z', color, 'none', 0, opacity);
    };
    const crown = (x, y, size, color) =>
        at(x, y,
            p('M-18 3L-13 -1Q-12 -5 -8 -4L-4 -6Q1 -9 5 -5Q10 -6 12 -2L18 3L9 2L5 4L-3 1L-9 3Z', color) +
            repeat(28, (i) => {
                const u = i * 1.2 - 16;
                return at(u, .019 * u * u - random() * 6, p('M-3 2L0 -2L4 1L2 1L4 3Z', color), u * 1.3);
            }), 0, size);
    const tree = (x, y, size, color) =>
        at(x, y,
            p('M-2 0L0 -15L-10 -22L0 -17L1 -31L-6 -35L1 -33L3 -42L3 -27L14 -32L3 -24L2 0Z', color) +
            crown(2, -39, .82, color) + crown(13, -31, .63, color) +
            crown(-9, -29, .74, color) + crown(-12, -21, .56, color), 0, size);
    // The tall bent trunk and its two separate fans must read even in hand.
    const crooked =
        p('M157 481L162 463L161 458L151 454L162 455L164 448L173 441L176 440L179 441L175 444L167 450L165 459L166 462L162 481Z', ink) +
        crown(152, 453, .66, ink) + at(180, 442, crown(0, 0, .92, ink), 10);
    const grass = (start, end, ground, color, opacity = 1) =>
        repeat((end - start) * 2, (i) => {
            const x = start + i / 2, y = ground(x) + random() * 3;
            const h = 1 + random() ** 2 * 5;
            return p('M' + pt(x, y) + 'l' + pt(h * .7, -h) + 'l' + pt(1.6 - h * .7, h) + 'Z', color, 'none', 0, opacity);
        });
    // Each rut follows the same climb, from the near bend to the crest.
    const track = (a, b) => {
        const edge = (t) => [
            [142 + 78 * t, 514], [73 + 67 * t, 489], [141 + 29 * t, 488], [169 + 22 * t, 470],
            [193 + 16 * t, 454], [253 + 9 * t, 460], [239 + 4 * t, 448],
        ];
        const curve = ([start, c1, c2, bend, c3, c4, end]) =>
            `${start}C${c1} ${c2} ${bend}C${c3} ${c4} ${end}`;
        return 'M' + curve(edge(a)) + 'L' + curve(edge(b).reverse()) + 'Z';
    };
    return [
        grad('hill', ['584569', '392944', '231b33']) +
            '<radialGradient id="fog"><stop stop-color="#ede3fc" stop-opacity=".52"/>' +
            '<stop offset="1" stop-color="#ede3fc" stop-opacity="0"/></radialGradient>' +
            grad('median', ['554560', '594961:.74', '8f846e:0']) +
            grad('track', ['f0e6da', 'dbced1', 'b0a2b9']),
        ridge(443, 1, 'b39dd2', .22) +
            ridge(453, 3, wash, .28) +
            ridge(464, 5, wash, .45) +
            box(67, 425, 269, 66, 'url(#fog)') +
            repeat(42, (i) => crown(i * 9, 475 + random() * 6, .18 + random() * .36, '796888')) +
            p('M0 476Q73 467 146 485Q206 470 245 472T360 475V512H0Z', '756585') +
            tree(55, 492, .73, '453756') + tree(83, 482, .55, '534567') +
            tree(112, 479, .84, pine) + tree(197, 461, .37, '534260') +
            tree(215, 455, .50, pine) + tree(229, 453, .34, '483858') +
            tree(267, 459, .35, '514164') + tree(321, 480, .37, '514164') +
            // Both flanks fall away from the road. Keep the far bend on the skyline.
            p('M0 503C69 491 122 483 169 465S232 446 250 449C301 454 325 481 360 490V515H0Z', 'url(#hill)') +
            p('M95 500Q140 480 169 465Q215 443 250 449C301 454 325 481 360 490V515H129Z', wash, 'none', 0, .4) +
            at(-6, -6, crooked) + tree(21, 517, 1.67, ink) + tree(76, 496, .77, pine) +
            p('M0 501Q84 495 142 482L126 515H0ZM157 492C253 438 262 468 360 497V515H173Z', pine) +
            grass(0, 135, (x) => 502 - x * x * .001, pine) +
            grass(213, 360, (x) => 463 + Math.abs(x - 246) ** 1.4 * .047 + Math.sin(x / 6), pine) +
            p(track(0, 1), 'url(#track)') +
            p(track(.38, .62), 'url(#median)') +
            p(track(.16, .19) + track(.78, .81), '726776', 'none', 0, .32) +
            repeat(48, () => dot(143 + random() * 41, 502 + random() * 10, random() * .74, '514555', 'none', 0, .5)) +
            p('M0 515Q85 508 111 494L147 515ZM178 497C249 459 276 489 360 508V515H216Z', ink) +
            grass(6, 112, (x) => 516 - x * x * .0016, ink) +
            grass(246, 360, (x) => 480 + (x - 246) ** 1.4 * .04, ink) +
            repeat(32, (i) => {
                const x = i < 10 ? 18 + random() * 86 : 210 + random() * 140;
                const y = x < 110 ? 513 - x * .09 : 482 + (x - 235) * .19;
                const base = y + random() * 15;
                return grass(x, x + 3 + Math.floor(random() * 10), (u) => base + (u - x) * .3, wash, .1);
            }),
    ];
}

// All four ranks use the same dry brush silhouette. Only the paper dye changes.
function inkTitle(t) {
    const random = rng(2192);
    const paper = ['e4d6ef', 'faf7ef', 'abe6df', 'ffd88c'][t];
    return at(
        -5,
        269,
        repeat(155, () => {
            const y = 55 * (random() - 0.5),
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
}

function Ink(t) {
    const [light] = palette[t];
    const [defs, road] = postRoad();
    return [
        grad('ink', ['20152d', '251933', '3b2656']) + defs,
        box(0, 254, 360, 260, 'url(#ink)') +
            inkTitle(t) +
            road +
            box(0, 0, 360, 512, 'none', 13, light, 4, .78) +
            box(290, 230, 39, 44, 'ac283f', 3) +
            box(292, 232, 35, 40, 'none', 2, 'f7efdf', 0.8),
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
