// Transparent overlays for the three in-game layouts. Live labels and seals are placed by CardFaceLayout.
// Run with Node + sharp from the repository root.
const path = require('node:path');
const sharp = require('sharp');
const {
    drawing: { at, box, dot, grad, l, mirror, p, pt, repeat, ring, rng, star },
} = require('./card-studies/plates.cjs');
const output = path.resolve(__dirname, '../Presentation/CardFrames');
// node devtools/violet-frames.cjs --prisoner builds both active frames and their energy cups.
const prisoner = process.argv.includes('--prisoner');
const prefix = prisoner ? 'Prisoner.' : '';
// Replace the purple stock and its reflections before rasterization. Silver, blue,
// jade and gold are rarity cues, so they keep their original hues.
const garnet = {
    // Glass, bevels and energy cup
    '9161ff': 'c3273b', ab89eb: 'ef7c83', '38204c': '77172c', '34243f': '621827',
    '202d4e': '521a30', e5cfff: 'ffcec3', '180f2a': '330b17', '1f123c': '570d21',
    '1e112e': '480d1e', dec5ff: 'ffcbbb', '9376d6': 'e95462', a587df: 'e65359',
    ece0ff: 'ffbcae', '211332': '430d19', '1a1330': '47101f', '09071a': '230711',
    '201635': '5a1224', '09061a': '2b0612', '0c091e': '300714', '130e26': '430c1b',
    '150e28': '4b0e1c', b386ff: 'ff7862', '644bc5': 'b31736',
    // Full-art veils
    '100923': '300810', '151032': '520d1e', '191031': '500d1b', '180e2c': '470c19',
    '100920': '330812', '100922': '380713', '120a24': '3a0915', '251443': '751428',
    '1a0b17': '400913', '231122': '580c1c', '190c1b': '350912', '190e20': '400a18',
    '1b0c19': '3b0715', '723135': 'a32130', '1d1225': '370912', '221327': '460d19',
    // Lacquer, mist, ridges, and pines
    '20152d': '450f1c', '251933': '531022', '3b2656': '90192e', '21142e': '400c19',
    'ac283f': 'c3273b', 'c3b3d9': 'efafa1', '1d152e': '310d16', '352846': '5e1824',
    '584569': 'a94746', '392944': '721e2a', '231b33': '43101b', 'ede3fc': 'ffe7c9',
    'b39dd2': 'f78672', '796888': 'bd6353', '756585': 'b85349', '453756': '712433',
    '534567': '95303d', '534260': '902838', '483858': '732030', '514164': '872234',
    '554560': '924431', '594961': 'ab644b', 'b0a2b9': 'dd9685',
};
function render(svg) {
    if (prisoner) svg = svg.replace(/#([a-f0-9]{6})\b/g, (color, key) => garnet[key] ? '#' + garnet[key] : color);
    return sharp(Buffer.from(svg)).png();
}

// Rasterize only on request. Frame builds use the checked-in PNGs.
async function inkSeals() {
    const { execFileSync } = require('node:child_process');
    const file = process.env.INK_SEAL_FONT || path.join(process.env.LOCALAPPDATA, 'Microsoft/Windows/Fonts/经典繁角隶.TTF');
    const outlines = execFileSync('powershell.exe', ['-NoProfile', '-NonInteractive', '-Command', `
        $ErrorActionPreference = 'Stop'
        Add-Type -AssemblyName PresentationCore
        $face = [Windows.Media.GlyphTypeface]::new([uri]$env:INK_SEAL_FONT)
        # This traditional display font maps the glyph for U+64CA to U+51FB.
        foreach ($code in 0x653B, 0x51FB, 0x6280, 0x80FD, 0x529B) {
            $id = $face.CharacterToGlyphMap[$code]
            if (!$id) { throw "Missing glyph $code" }
            $shape = $face.GetGlyphOutline($id, 200, 200)
            $shape.ToString([Globalization.CultureInfo]::InvariantCulture)
        }
    `], { env: { ...process.env, INK_SEAL_FONT: file }, encoding: 'utf8', windowsHide: true });
    const [gong, ji, skill, neng, li] = outlines.trim().split(/\r?\n/);
    async function glyph(outline, width, height, top) {
        // A fine overprint keeps the horizontal hairlines visible at hand size.
        const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="800" height="800" viewBox="0 -175 200 200">
            <path d="${outline.replace(/^F[01]\s*/, '')}" fill="#fff6df" stroke="#fff6df" stroke-width="2.4"
                stroke-linejoin="round"/></svg>`;
        const input = await sharp(Buffer.from(svg)).trim().resize(width, height, { fit: 'fill' }).png().toBuffer();
        return { input, left: (224 - width) / 2, top };
    }
    async function stamp(type, upper, lower) {
        await sharp({ create: { width: 224, height: 312, channels: 4, background: '#00000000' } })
            .composite([await upper, await lower]).png().toFile(path.join(output, 'Ink.' + type + 'Seal.png'));
    }
    await stamp('Attack', glyph(gong, 184, 128, 10), glyph(ji, 190, 152, 151));
    await stamp('Skill', glyph(skill, 182, 138, 10), glyph(neng, 182, 142, 160));
    await stamp('Power', glyph(neng, 182, 142, 10), glyph(li, 170, 132, 166));
}

// Keep the pool icon's silhouette, including the gaps between the feet.
// The Ancient cup follows the gilded title instead of the narrow bronze underline.
const inkPaper = [prisoner ? 'ffb9ac' : 'e4d6ef', 'faf7ef', 'abe6df', 'ffd88c', 'ffe1a3'];
async function inkCups() {
    const width = 296, height = 296;
    const mask = await sharp(path.join(__dirname, '../images/character/EnergyIconBig.png'))
        .resize(width, height).png().toBuffer();
    const inset = await sharp(mask).extractChannel('alpha').dilate(8).raw().toBuffer();
    const solid = color => sharp({ create: { width, height, channels: 3, background: '#' + color } });
    for (const [tier, name] of levels.entries()) {
        const face = await solid(inkPaper[tier]).joinChannel(inset, { raw: { width, height, channels: 1 } })
            .png().toBuffer();
        await solid(prisoner ? '43101b' : '251b32').composite([{ input: face }, { input: mask, blend: 'dest-in' }])
            .png().toFile(path.join(output, prefix + 'Ink.' + name + '.Cup.png'));
    }
}

const levels = ['Basic', 'Common', 'Uncommon', 'Rare', 'Ancient'];
// Frosted lilac, moon silver, aquamarine, warm gold and opal.
const palette = [
    prisoner ? ['ff877b', 'a01a33', 'ffe5cf'] : ['c599ea', '81649e', 'eddafa'],
    ['e4dfef', '908ba7', 'ffffff'],
    ['76e2e6', '4182b1', 'daffff'],
    ['ffc666', 'ae6932', 'fff0c1'],
    ['95ffef', '8063db', 'fff6dc'],
];
const rim = 'url(#rim)';
function marks(t, x, y, step, r, color = palette[t][0]) {
    return repeat(t + 1, (i) => star(x + (i - t / 2) * step, y, r, color));
}
// Echo the inline EnergyIcon's two finials, swept spout and three feet.
function glassCup(light, white) {
    const bowl =
        'M-32 438Q-29 428 -17 432C-4 437 4 445 29 426' +
        'C27 437 17 444 16 454L15 463Q14 471 0 471Q-14 471 -15 463L-16 454Q-18 440 -32 438Z';
    const vessel =
        l('M-12 468L-17 481L-8 470M-2 471L0 483L2 471M9 470L17 481L12 468', light, 1.6) +
            l('M-9 436V428M3 440V430', white, 1.8) +
            star(-9, 427, 3.8, light) +
            star(3, 429, 3.6, light) +
            p(bowl, 'url(#cupGlass)', 'url(#cupEdge)', 1.9) +
            l('M-31 437C-15 429 -5 455 27 430', white, 1.1, 0.66) +
            l('M-15 462L-10 464M10 464L15 462', light, 1.35, 0.85);
    return at(41, 36, at(0, -454, vessel), 0, .92);
}
function Refraction(t) {
    // Silver has neutral shadows. Blue glass gets its depth from the bevel, not a bright halo.
    const [light, white, spectrum, facet = 'ab89eb', foot = '38204c', cup = 'e5cfff'] = {
        Basic: [palette[0][0], palette[0][2], '9161ff'],
        Common: ['e8e5eb', 'ffffff', 'b5adc3', 'bbb5cd', '34243f'],
        Uncommon: ['82bdec', 'e2f3ff', '496ca9', '628bc8', '202d4e', '91acd8'],
        Rare: [palette[3][0], palette[3][2], 'f67f94'],
        Ancient: [palette[4][0], palette[4][2], 'b386ff'],
    }[levels[t]];
    const blueGlass = levels[t] === 'Uncommon';
    const edge = 'url(#prism)',
        glint = 'url(#sheen)';
    const glow = (x, y, rx, ry, k = 1) =>
        at(x, y, '<ellipse rx="' + rx + '" ry="' + ry + '" fill="url(#bloom)" opacity="' + k + '"/>');
    const flare = (x, y, k) => glow(x, y, k * 3, k * 2, 0.63) + star(x, y, k, 'fff');
    const defs =
        grad('prism', blueGlass
            ? [light, 'c4e4fa:1:.12', spectrum + ':1:.28', '92b9e9:1:.42', 'f6fcff:1:.47',
                '92c5ed:1:.54', facet + ':1:.7', 'cae3f5:1:.86', light]
            : [light, white, spectrum, white, light, facet, white, light], 0.81, 0.96) +
        grad('sheen', [light + ':0', white + ':.94', light + ':.11'], 1, 0.18) +
        grad('chroma', [spectrum + ':0', spectrum + ':.7', light, white, light + ':.04'], 0.93, 0.4) +
        grad('line', [light + ':.04', light + ':.75', white + ':.76', light + ':.3'], 1, 0) +
        grad('mist', ['180f2a:0', '1f123c:.48', '180f2a:.94', '180f2a']) +
        grad('violet', ['180f2a', '1e112e', foot]) +
        grad('panel', ['dec5ff:.235', '9376d6:.15', 'a587df:.1', 'ece0ff:.17'], 0.13, 1) +
        grad(
            'hairline',
            [white + ':.92', light + ':.61', spectrum + ':.32', light + ':.54', white + ':.85'],
            0.42,
            0.86,
        ) +
        grad('cupEdge', [white, light, cup, white, light], 0.86, 1) +
        // Keep the highlights at the rim and a dark glass well behind the live numeral.
        grad('cupGlass', [light + ':.34:0', '1a1330:.94:.3', '09071a:.98:.56', '201635:.92:.8', light + ':.28:1'], .92, .35) +
        '<radialGradient id="cupShade"><stop stop-color="#09061a"/>' +
        '<stop offset=".38" stop-color="#0c091e" stop-opacity=".91"/>' +
        '<stop offset=".64" stop-color="#130e26" stop-opacity=".48"/>' +
        '<stop offset="1" stop-color="#150e28" stop-opacity="0"/></radialGradient>' +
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
        glow(0, 518, 203, 198, blueGlass ? .19 : .29) +
        glow(360, 238, 123, 212, 0.14);
    // Extend the rounded inner page and its corner rules around the taller description.
    const panel =
        box(20, 203, 320, 290, 'url(#panel)', 26) +
        box(21, 204, 318, 288, 'none', 25, edge, 1.35, .86) +
        star(22, 240, 10, 'fff') +
        star(264, 492, 9, 'fff');
    const label =
        '<text x="180" y="265" font-size="9" text-anchor="middle" font-family="Consolas" letter-spacing="5" fill="#' +
        light +
        '">' + (prisoner ? 'PRISONER' : 'SUNQIAN') + '</text>' +
        l('M45 445H315', light, 1, .8) +
        marks(t, 180, 464, 19, 7, light) +
        (t >= 2 ? mirror(l('M30 294V455Q30 482 57 482H108', light, 1.3, .8)) : '') +
        (t === 3 ? mirror(star(107, 482, 5, white) + star(30, 293, 4, light)) : '');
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
    // A wider, softer reflection sweeps along the bottom.
    const lower =
        p('M2 421C13 475 83 501 180 510H33Q2 510 2 479Z', edge, 'none', 0, 0.51) +
        p('M2 441Q34 489 155 510H92Q19 490 2 441Z', 'url(#chroma)', 'none', 0, 0.77) +
        p('M3 443C29 483 76 499 149 510C77 502 27 486 3 443Z', white, 'none', 0, 0.84) +
        l('M3 405Q8 458 31 490Q59 504 114 510', white, 1.1, 0.84) +
        glow(31, 490, 63, 45, blueGlass ? .42 : .59) +
        flare(31, 490, 8);
    const cost = dot(41, 36, 55, 'url(#cupShade)') + glassCup(light, white);
    if (levels[t] === 'Ancient') {
        // No inner page on a full-art card. The native flame sits at (180, 0).
        const veil = grad('veil', ['100923:.94:0', '151032:.72:.075', '191031:0:.17',
            '180e2c:0:.56', '100920:.24:.63', '100922:.76:.71', '120a24:.79:.88', '251443:.48:1']);
        const head = mirror(l('M75 34Q90 58 180 58', 'url(#line)', 1) + flare(83, 42, 4)) +
            flare(180, 58, 4);
        // Five lights, with a cut crystal in the centre and concentric orbital arcs.
        const jewel = at(180, 495,
            ring(0, 0, 20, edge, 1.1) + ring(0, 0, 16, light, .65, .64) +
            l('M-49 0Q0 -16 49 0Q0 16 -49 0Z', edge, .95) +
            p('M0 -24L11 0L0 24L-11 0Z', edge, white, 1) +
            p('M0 -22V0H-10ZM0 22V0H10Z', '644bc5', 'none', 0, .75) +
            glow(0, 0, 56, 39, .53) + star(0, 0, 12, 'fff'), 0, .62) +
            mirror(flare(157, 495, 4.6) + flare(145, 495, 2.8) +
                p('M62 493L145 495L62 494Z', 'url(#line)'));
        const rays = mirror(p('M1 203L13 252L1 309Z', edge, 'none', 0, .72) +
            l('M5 147L13 252L5 323', edge, .85) + flare(13, 252, 5));
        return [defs + veil, box(0, 0, 360, 512, 'url(#veil)') +
            glow(0, 518, 207, 116, .22) + glow(360, 8, 157, 88, .18) +
            upper + lower + head + rays + jewel + bevel + border, 34, cost];
    }
    const accent = (t >= 2 ? star(315, 12, 3.3, white) : '') + (t === 3 ? star(64, 502, 3.8, white) : '');
    return [defs, base + upper + lower + accent + panel + label + bevel + border, 34, cost];
}

function roadsidePines(random, ink) {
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
    return { crown, tree, crooked };
}

// Dim the mountain skyline behind longer rules. Leave the foreground road in full light.
function postRoad() {
    const random = rng(307),
        wash = 'c3b3d9',
        ink = '1d152e',
        pine = '352846';
    const { crown, tree, crooked } = roadsidePines(random, ink);
    // Successive translucent ridges let the paper show through between the pines.
    const ridge = (y, phase, color, opacity) => {
        const points = repeat(183, (i) => {
            const x = i * 2;
            const h = 5 * Math.sin(x / 19 + phase) + 2 * Math.sin(x / 6) + 4 * random();
            return 'L' + pt(x, y + h);
        });
        return p('M-2 512' + points + 'V512Z', color, 'none', 0, opacity);
    };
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

// The full-art variant reduces the broad paper stroke to a fine gilded underline.
function inkTitle(t) {
    const random = rng(2192);
    const ancient = levels[t] === 'Ancient';
    const paper = ancient ? 'url(#bronze)' : inkPaper[t];
    return at(
        ancient ? 71 : -5,
        ancient ? 61 : 269,
        repeat(ancient ? 16 : 155, () => {
            const y = 55 * (random() - 0.5),
                start = random() * 62,
                end = 370 - random() * 54;
            return p(
                ancient ? `M${start} ${y / 7}Q147 2 ${end} -3 Q129 ${y / 9} ${start} ${y / 7}` :
                    `M${start} ${y}Q147 ${y + 3} ${end} ${y - random() * 5} Q129 ${y + 10} ${start} ${y}`,
                paper,
                'none',
                0,
                0.4 + random() * 0.6,
            );
        }),
        -3.3,
        ancient ? .6 : 1,
    );
}

function Ink(t) {
    const [light] = palette[t];
    const ancient = levels[t] === 'Ancient';
    const seal = at(ancient ? 9 : 0, ancient ? -218 : 0,
        box(290, 230, 39, 44, 'ac283f', 3) + box(292, 232, 35, 40, 'none', 2, 'f7efdf', 0.8));
    if (ancient) {
        const gold = 'ffe1a3', random = rng(815);
        const corner = l('M7 92V20H19V8H67M7 13Q7 7 13 7H29V14H13V30H7', gold, 1.25);
        // Keep the tallest silhouettes at the sides, clear of the last centred line.
        const pines = color => {
            const { tree, crooked } = roadsidePines(rng(307), color);
            return tree(25, 495, .57, color) + tree(44, 493, .34, color) +
                at(66, 497, at(-160, -481, crooked), 0, .91) +
                tree(104, 495, .38, color) + tree(119, 498, .26, color) +
                tree(302, 492, .38, color) + tree(324, 496, .68, color) + tree(343, 497, .29, color);
        };
        // Backlight the same pine silhouettes with a fine sunset rim.
        const road = box(0, 451, 360, 56, 'url(#haze)') + dot(220, 496, 10, 'url(#sun)') +
            at(.45, -1.1, pines(gold), 0, 1, .72) + pines('1d1225') +
            p('M0 495L49 491L73 496L104 493L149 500L218 495L255 498L299 489L360 497V512H0Z', '221327', gold, .7, .8) +
            p('M127 512Q111 503 217 495Q142 503 152 512ZM164 512Q154 502 219 495Q179 502 192 512Z', 'url(#bronze)') +
            repeat(3, i => at(247 + i * 15, [490, 483, 486][i],
                p('M-10 -4Q-3 -4 0 0Q4 -5 11 -4Q3 -2 0 3Q-4 -2 -10 -4Z', gold), -14, .81 - i * .16));
        const gilding = repeat(110, i => {
            const x = random() * 360, y = i < 55 ? 5 + random() * 12 : 488 + random() * 20;
            return at(x, y, p('M-2 0L0 -1L2 0L0 1Z', gold), random() * 180, .3 + random(), .38 + random() * .62);
        });
        return [grad('sun', ['fff9d2', 'ffcd76', 'ed6c40']) +
            grad('haze', ['ec9765:0:0', 'ffbf83:.14:.44', 'ffd09b:.49:.79', 'eaa16a:0:1']) +
            grad('bronze', ['ffcd7a', 'fff5c9', '9a563a', 'ffcb79', 'fff7d6', 'c87648'], .19, 1) +
            grad('dusk', ['1a0b17:.94:0', '231122:.75:.08', '341529:0:.17', '240f22:0:.56',
                '190c1b:.25:.63', '190e20:.78:.71', '1b0c19:.8:.89', '723135:.52:1']),
            box(0, 0, 360, 512, 'url(#dusk)') + road +
            inkTitle(t) + gilding + seal + mirror(corner + at(360, 512, corner, 180)) +
            box(1.5, 1.5, 357, 509, 'none', 12, 'url(#bronze)', 3), 13];
    }
    const [landscape, hills] = postRoad();
    const defs = landscape + grad('shade', ['21142e:0:0', '21142e:.52:.38', '21142e:.52:.67', '21142e:0:1']);
    const shade = box(0, 395, 360, 110, 'url(#shade)');
    return [
        grad('ink', ['20152d', '251933', '3b2656']) + defs,
        box(0, 254, 360, 260, 'url(#ink)') +
            inkTitle(t) +
            hills + shade +
            box(0, 0, 360, 512, 'none', 13, light, 4, .78) +
            seal,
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
    if (process.argv.includes('--seal')) return inkSeals();
    if (process.argv.includes('--cup')) return inkCups();
    if (prisoner) await inkCups();
    for (const draw of [Refraction, Ink, Astrolabe]) {
        if ((prisoner || process.argv.includes('--active')) && draw === Astrolabe) continue;
        for (const [tier, name] of levels.entries()) {
            if (name === 'Ancient' && draw === Astrolabe) continue;
            if (process.argv.includes('--ancient') && name !== 'Ancient') continue;
            const [defs, content, r, cost] = draw(tier),
                [light, dark, white] = palette[tier];
            const svg = `<svg width="900" height="1266" viewBox="0 0 360 512" preserveAspectRatio="none" xmlns="http://www.w3.org/2000/svg">
                <defs>${defs}${grad('rim', [dark, white, light, dark, white, light], 1, 0.6)}
                <clipPath id="trim">${box(0, 0, 360, 512, 'fff', r)}</clipPath></defs>
                <g clip-path="url(#trim)">${content}</g></svg>`;
            await render(svg).toFile(path.join(output, prefix + draw.name + '.' + name + '.png'));
            if (cost) {
                // Clip the removable cup and its shadow just inside the permanent bevel.
                const layer = `<svg width="240" height="240" viewBox="0 0 96 96" xmlns="http://www.w3.org/2000/svg">
                    <defs>${defs}<clipPath id="inset">${box(5, 5, 350, 502, 'fff', r - 5)}</clipPath></defs>
                    <g clip-path="url(#inset)">${cost}</g></svg>`;
                await render(layer).toFile(path.join(output, prefix + draw.name + '.' + name + '.Cup.png'));
            }
        }
    }
})();
