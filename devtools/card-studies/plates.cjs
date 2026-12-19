// Offline art-direction studies. All coordinates are in a 360 x 512 print area.
const fs = require('node:fs'),
    path = require('node:path'),
    sharp = require('sharp');
const root = path.resolve(__dirname, '../..');
const output = path.join(root, '.builds/atelier');
const cards = [
    ['SunqianScript', '孙乾剧本', '技能', 1, ['激活剧本。', '消耗。'], ['剧本', '消耗'], '基本'],
    [
        'StarryNightStrike',
        '星夜打击',
        '攻击',
        1,
        ['造成7点伤害。', '在你的回合结束时，从手牌中', '打出此牌攻击随机敌人。'],
        ['手牌'],
        '普通',
    ],
    ['OneManOneCity', '一人一城剧本', '能力', 2, ['获得6层覆甲。', '激活剧本。'], ['覆甲', '剧本'], '罕见'],
    [
        'BombardChibiScript',
        '炮轰赤壁剧本',
        '技能',
        3,
        ['给予所有敌人7层灼烧。', '所有敌人本回合失去7点力量。', '激活剧本。消耗。'],
        ['灼烧', '力量', '剧本', '消耗'],
        '稀有',
    ],
];
const fonts = {
    sans: 'Microsoft YaHei',
    song: 'STZhongsong',
    kai: 'KaiTi',
    brush: 'STXingkai',
    mark: 'STXinwei',
    hei: 'SimHei',
    num: 'Bodoni MT',
    mono: 'Consolas',
    impact: 'Impact',
    roman: 'Georgia',
};
const hex = (s) => (s === 'none' || s.startsWith('url(') || s[0] === '#' ? s : '#' + s);
const pt = (x, y) => x.toFixed(2) + ' ' + y.toFixed(2);
const group = (tr, s, a = 1) => `<g transform="${tr}" opacity="${a}">${s}</g>`;
const at = (x, y, s, r = 0, k = 1, a = 1) => group(`translate(${x} ${y}) rotate(${r}) scale(${k})`, s, a);
const mirror = (s) => s + group('translate(360 0) scale(-1 1)', s);
const repeat = (n, f) => Array.from({ length: n }, (_, i) => f(i)).join('');
const pen = (c, b, w, a) => `fill="${hex(c)}" stroke="${hex(b)}" stroke-width="${w}" opacity="${a}"`;
const p = (d, c, b = 'none', w = 1, a = 1) => `<path d="${d}" ${pen(c, b, w, a)}/>`;
const l = (d, b, w = 1, a = 1) => p(d, 'none', b, w, a);
const box = (x, y, width, height, c, r = 0, b = 'none', w = 1, a = 1) =>
    `<rect x="${x}" y="${y}" width="${width}" height="${height}" rx="${r}" ${pen(c, b, w, a)}/>`;
const dot = (x, y, r, c, b = 'none', w = 1, a = 1) => `<circle cx="${x}" cy="${y}" r="${r}" ${pen(c, b, w, a)}/>`;
const ring = (x, y, r, c, w = 1, a = 1) => dot(x, y, r, 'none', c, w, a);
const star = (x, y, r, c) => at(x, y, p('M0 -1 Q.1 -.1 1 0Q.1 .1 0 1Q-.1 .1 -1 0Q-.1 -.1 0 -1Z', c), 0, r);
const grad = (name, stops, x = 0, y = 1) =>
    `<linearGradient id="${name}" x2="${x}" y2="${y}">` +
    stops
        .map((s, i) => {
            const [c, a = 1, o = i / (stops.length - 1)] = s.split(':');
            return `<stop offset="${o}" stop-color="${hex(c)}" stop-opacity="${a}"/>`;
        })
        .join('') +
    '</linearGradient>';
function rng(seed) {
    return () => (seed = (seed * 16807) % 2147483647) / 2147483647;
}
const widthOf = (s, size) => [...s].reduce((n, x) => n + (x.charCodeAt(0) > 255 ? 1 : 0.57), 0) * size;
function design(id, v, index, blank = false) {
    const [key, name, type, cost, lines, keywords] = cards[index];
    const random = rng(1973 + id * 73 + v);
    let defs = '',
        s = '',
        clip = box(4, 4, 352, 504, 'fff', 12);
    const add = (...pieces) => {
        s += pieces.join('');
    };
    const text = (str, x, y, size, color, f = 'song', anchor = 'middle', extra = '') =>
        blank
            ? ''
            : `<text x="${x}" y="${y + size * 0.36}" fill="${hex(color)}" font-family="${
                  fonts[f]
              }" font-size="${size}" text-anchor="${anchor}" ${extra}>${str}</text>`;
    const micro = (str, x, y, color, size = 10, anchor = 'middle', tracking = 1.45) =>
        text(str, x, y, size, color, 'mono', anchor, `letter-spacing="${tracking}"`);
    const title = (x, y, size, c, f = 'song', align = 'middle', max = 262, extra = '') =>
        text(name, x, y, Math.min(size, max / name.length), c, f, align, extra);
    const vertical = (x, y, size, c, f = 'brush', gap = 2, str = name) =>
        [...str].map((ch, i) => text(ch, x, y + i * (size + gap), size, c, f)).join('');
    const info = (x, y, c, f = 'song', size = 19, space = 30, hi = c, align = 'middle', width = 303) =>
        lines
            .map((str, i) => {
                const z = Math.min(size, width / widthOf(str, 1));
                for (const word of keywords) str = str.replace(word, `<tspan fill="${hex(hi)}">${word}</tspan>`);
                return text(str, x, y + (i - (lines.length - 1) / 2) * space, z, c, f, align);
            })
            .join('');
    const stars = (x, y, c, step = 14, size = 5) =>
        repeat(index + 1, (i) => star(x + (i - index / 2) * step, y, size, c));
    const emblem = (x, y, c, fg, size = 21, f = 'num') =>
        dot(x, y, size, c) + text(cost, x, y - 1, size * 1.45, fg, f);

    const art = (x, y, w, h, shape = box(x, y, w, h, 'fff'), back = '111113', ox = 0, oy = 0) => {
        const scale = Math.max(w / 250, h / 190),
            W = 250 * scale,
            H = 190 * scale;
        defs += '<clipPath id="illustration">' + shape + '</clipPath>';
        if (blank) {
            defs +=
                '<mask id="window" maskUnits="userSpaceOnUse" x="0" y="0" width="360" height="512">' +
                box(0, 0, 360, 512, 'fff') +
                '<g clip-path="url(#illustration)">' +
                box(0, 0, 360, 512, '000') +
                '</g></mask>';
            s = '<g mask="url(#window)">' + s + '</g>';
        } else {
            const data = fs.readFileSync(path.join(root, 'images/cards', key + '.png')).toString('base64');
            add(
                `<g clip-path="url(#illustration)">`,
                box(x, y, w, h, back),
                `<image x="${x + (w - W) / 2 + ox}" y="${
                    y + (h - H) / 2 + oy
                }" width="${W}" height="${H}" xlink:href="data:image/png;base64,${data}"/></g>`,
            );
        }
    };
    const finish = () =>
        `<svg width="720" height="1024" viewBox="0 0 360 512" xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" stroke-linejoin="round"><defs>${defs}<clipPath id="trim">${clip}</clipPath></defs><g clip-path="url(#trim)">${s}</g></svg>`;
    const base = (c) => add(box(0, 0, 360, 512, c));
    const rule = (y, c, x = 24, end = 336, w = 1) => l(`M${x} ${y}H${end}`, c, w);
    const dash = (x, y, w, c) => repeat(Math.floor(w / 8), (i) => box(x + i * 8, y, 4, 1.3, c));
    const dots = (x, y, n, c, dx = 8) => repeat(n, (i) => dot(x + dx * i, y, 1.4, c));

    const no = ['01', '02', '03', '04'][index];
    const cream = 'fff2d6',
        red = 'b13823',
        black = '191b21';

    // 01. Film stock, lobby ticket, and a two-part reserved-seat stub.
    if (id === 1) {
        const stock = 'f2e4bd',
            navy = '162833',
            cinnabar = 'ce3a26';
        const perf = (x, y, n, vertical, c) =>
            repeat(n, (i) =>
                box(
                    x + (vertical ? 0 : i * 17),
                    y + (vertical ? i * 17 : 0),
                    vertical ? 7 : 11,
                    vertical ? 10 : 7,
                    c,
                    1.5,
                ),
            );
        const code = (x, y, n, h, c) => repeat(n, (i) => box(x + i * 3, y, random() * 2.45 + 0.35, h, c));
        const side = v === 3;
        clip =
            v === 2
                ? p('M4 4H356V438A11 11 0 0 0 356 460V508H4V460A11 11 0 0 0 4 438Z', 'fff')
                : side
                ? p('M4 5H356V398a10 10 0 0 0 0 20V507H4V418a10 10 0 0 0 0 -20Z', 'fff')
                : box(4, 4, 352, 504, 'fff', 6);
        if (v === 1) {
            base(navy);
            add(
                perf(11, 66, 13, true, stock),
                perf(342, 66, 13, true, stock),
                title(183, 35, 32, stock, 'hei'),
                box(24, 16, 38, 39, cinnabar),
                text(cost, 43, 34, 31, stock, 'impact'),
                micro('A' + no, 316, 37, stock, 14),
            );
            art(25, 65, 310, 215, undefined, navy, 0, 10);
            add(
                box(5, 285, 350, 31, stock),
                mirror(repeat(6, (i) => p(`M${9 + i * 18} 288h10l-11 25h-10Z`, navy))),
                text(type, 180, 300, 18, navy, 'hei'),
                info(180, 385, stock, 'sans', 18, 29, 'ff9857'),
                dash(13, 449, 335, stock),
                micro('SUNQIAN   /   35 MM', 28, 477, stock, 11, 'start'),
                code(233, 464, 34, 23, stock),
            );
        } else if (v === 2) {
            base(stock);
            add(
                box(5, 5, 350, 41, cinnabar),
                text('孙 乾 电 影 制 片 厂', 25, 25, 15, stock, 'hei', 'start'),
                micro('35MM  /  ' + no, 333, 25, stock, 13, 'end'),
            );
            art(17, 57, 326, 208, undefined, navy, 0, 18);
            add(
                box(17, 265, 326, 12, navy),
                perf(24, 267, 19, false, stock),
                title(21, 312, 35, navy, 'song', 'start', 239),
                text(cost, 306, 309, 52, cinnabar, 'impact'),
                rule(342, navy, 18, 342, 2),
                info(26, 397, navy, 'song', 18, 26, cinnabar, 'start'),
                dash(15, 449, 337, navy),
                text(type + '票', 61, 476, 18, cinnabar, 'hei'),
                micro('ADMIT ONE', 169, 477, navy, 12),
                code(244, 464, 33, 24, navy),
            );
        } else {
            base('f5e4bc');
            add(
                box(9, 9, 342, 494, 'none', 2, cinnabar, 1.4),
                box(16, 17, 328, 43, navy),
                title(180, 38, 29, stock, 'song'),
                micro('NO.', 41, 38, stock),
                micro(no, 316, 38, stock, 15),
            );
            art(16, 65, 328, 222, undefined, navy, 0, 13);
            add(
                info(180, 347, navy, 'song', 19, 29, cinnabar),
                dash(20, 408, 320, cinnabar),
                code(26, 430, 32, 51, navy),
                micro('SUNQIAN', 187, 441, cinnabar),
                text('入场券', 187, 467, 21, navy, 'song'),
                l('M249 416V499', cinnabar),
                text(cost, 304, 451, 60, cinnabar, 'num'),
                at(264, 460, vertical(0, -9, 14, navy, 'hei', 2, type)),
                at(
                    293,
                    279,
                    ring(0, 0, 34, cinnabar, 2) +
                        ring(0, 0, 30, cinnabar) +
                        text('验 讫', 0, 0, 17, cinnabar, 'hei') +
                        micro('P A S S', 0, 16, cinnabar, 7),
                    -18,
                ),
            );
        }
    }

    // 02. A continuous spectrum refracts across the cut edges.
    if (id === 2) {
        const ice = 'd8f6ff',
            blue = '82cde7';
        defs +=
            grad('crystal', ['96bbee', 'fff', '967de3', '87eafa', 'f4eaff', '8197d9'], 0.84, 1) +
            grad('twilight', ['50638a', '13192e', '0c1323', '273452']) +
            grad('mist', ['0b1224:0', '0b1224:.8', '0b1224']) +
            grad('ray', ['fff:0', 'fff:.24', 'fff:0'], 1, 0.18);
        const pr = 'url(#crystal)';
        clip = box(5, 4, 350, 504, 'fff', v === 2 ? 34 : 18);
        base('url(#twilight)');
        if (v === 1) {
            art(16, 62, 328, 226, box(16, 62, 328, 226, 'fff', 11));
            add(
                box(12, 199, 336, 105, 'url(#mist)'),
                title(180, 36, 29, ice, 'sans'),
                text(cost, 36, 34, 32, ice, 'num'),
                ring(36, 35, 19, ice),
                rule(280, blue, 53, 307),
                box(138, 267, 84, 26, ice, 13),
                text(type, 180, 279, 15, black, 'sans'),
                info(180, 365, ice, 'sans', 18, 32, 'b6b6ff'),
                stars(180, 468, ice, 20, 7),
                mirror(l('M39 446V468H124', blue)),
                box(12, 11, 336, 490, 'none', 12, ice, 1, 0.5),
            );
        } else if (v === 2) {
            art(5, 4, 350, 289);
            add(
                box(0, 178, 360, 129, 'url(#mist)'),
                box(20, 222, 320, 266, 'c6dcff', 26, ice, 1, 0.16),
                box(21, 223, 318, 264, 'none', 25, pr, 1.3, 0.75),
                title(180, 263, 33, ice, 'song'),
                micro('S U N Q I A N', 180, 298, blue, 10),
                info(180, 374, ice, 'sans', 17, 31, '96efff'),
                text(cost, 298, 459, 42, ice, 'num'),
                stars(180, 456, ice, 18, 6),
                text(type, 55, 456, 16, ice, 'sans', 'start'),
                rule(429, blue, 47, 313, 0.65),
            );
        } else {
            art(9, 9, 342, 267);
            add(
                box(0, 185, 360, 111, 'url(#mist)'),
                p('M7 273L352 226V502H7Z', '141c33'),
                p('M7 251L352 231V493L7 501Z', 'e3ecff', ice, 2, 0.1),
                l('M8 273L353 226', pr, 2),
                text(cost, 53, 309, 58, ice, 'num'),
                title(98, 299, 31, ice, 'sans', 'start', 230),
                text(type, 101, 333, 15, blue, 'sans', 'start'),
                stars(294, 333, ice),
                rule(354, blue, 32, 326, 0.7),
                info(180, 416, ice, 'sans', 18, 29, 'a6f7fd'),
                p('M0 0H105L0 188Z', 'url(#ray)'),
            );
        }
        if (v === 2)
            add(
                p('M5 404Q25 483 176 508H4Z', pr, 'none', 0, 0.44),
                p('M311 7Q356 28 354 104L356 3Z', pr),
                star(23, 259, 10, 'fff'),
                star(264, 486, 9, 'fff'),
            );
        add(
            p('M-5 196L105 0H170L-5 295Z', 'url(#ray)', 'none', 0, 0.56),
            box(7, 6, 346, 500, 'none', v === 2 ? 33 : 17, pr, 4),
            l('M32 7H154M351 334V474', ice, 1.8),
            star(325, 11, 9, 'fff'),
        );
    }

    // 03. Ink, seal impressions, and dry brush work.
    if (id === 3) {
        const paper = 'f3ecd9',
            ink = '192327',
            verm = 'ba3423';
        const stamp = (x, y) =>
            at(
                x,
                y,
                box(-12, -21, 24, 42, verm, 2) +
                    box(-10, -19, 20, 38, 'none', 1, paper, 0.7) +
                    vertical(0, -9, 16, paper, 'mark', 1, type),
                4,
            );
        function swipe(x, y, w, h, c, angle) {
            return at(
                x,
                y,
                repeat(116, () => {
                    const b = h * (random() - 0.5),
                        start = random() * w * 0.19,
                        end = w - random() * w * 0.14;
                    return p(
                        `M${start} ${b}Q${w * 0.4} ${b + 3} ${end} ${b - random() * 5} Q${w * 0.35} ${
                            b + 10
                        } ${start} ${b}`,
                        c,
                        'none',
                        0,
                        0.36 + random() * 0.62,
                    );
                }),
                angle,
            );
        }
        const rocks = (x, y, q, c) =>
            at(
                x,
                y,
                repeat(3, (k) => {
                    let d = 'M0 0';
                    for (let j = 0; j <= 270; j += 2)
                        d +=
                            'L' +
                            pt(
                                j,
                                k * 21 +
                                    j * 0.28 +
                                    Math.sin(j * 0.054 + k) * 13 +
                                    Math.sin(j * 0.14) * 5 +
                                    random() * 8,
                            );
                    return p(d + 'V140H0Z', c, 'none', 0, [0.12, 0.26, 0.72][k]);
                }),
                0,
                q,
            );
        const geese = (x, y, c) =>
            repeat(6, (i) =>
                at(
                    x + i * 13,
                    y - i * 4 + random() * 9,
                    p('M-8 -5Q-3 -5 0 0Q4 -5 9 -4Q4 -4 0 3Q-4 -3 -8 -5Z', c),
                    -13,
                    1 - i * 0.07,
                ),
            );
        const spatters = (x, y, c) =>
            repeat(46, () =>
                dot(x + random() * 65 - 32, y + random() * 54 - 27, 0.35 + random() ** 4 * 2.6, c, 'none', 0, 0.64),
            );
        if (v === 1) {
            base(ink);
            art(4, 4, 352, 264);
            add(
                swipe(4, 273, 354, 54, paper, -4),
                title(178, 260, 34, ink, 'brush'),
                stamp(305, 256),
                dot(40, 264, 21, verm),
                text(cost, 40, 262, 30, paper, 'kai'),
                info(180, 354, paper, 'kai', 21, 34, 'eeba7c'),
                dot(249, 458, 22, 'df6545'),
                rocks(-3, 418, 0.8, 'b6c1bf'),
                group('translate(360 0) scale(-1 1)', rocks(-5, 417, 1, 'cdd2c5')),
                geese(246, 432, paper),
                stars(180, 459, paper),
            );
        } else if (v === 2) {
            clip = box(4, 4, 352, 504, 'fff', 3);
            base(paper);
            const shape = p('M11 19L283 13L278 262L258 259L220 266L177 257L124 276L82 261L51 267L11 262Z', 'fff');
            art(11, 13, 272, 266, shape, ink, index === 1 ? 26 : index === 0 ? 32 : 0);
            add(
                swipe(-31, 263, 361, 21, paper, 1),
                spatters(258, 257, ink),
                vertical(315, 39, 34, ink, 'brush', 4),
                stamp(316, 277),
                info(34, 353, ink, 'kai', 21, 35, verm, 'start'),
                rocks(-5, 428, 0.82, ink),
                geese(199, 460, ink),
                dot(304, 455, 26, verm),
                text(cost, 304, 453, 37, paper, 'brush'),
            );
        } else {
            base(paper);
            const window = dot(182, 154, 144, 'fff');
            art(38, 10, 288, 288, window);
            add(
                repeat(55, () =>
                    at(
                        182,
                        154,
                        l(
                            `M-134 -47A${140 + random() * 9} ${140 + random() * 9} 0 1 1 93 110`,
                            ink,
                            random() * 1.2,
                            0.34,
                        ),
                        random() * 22 - 42,
                    ),
                ),
                spatters(318, 201, ink),
                swipe(-23, 301, 411, 58, ink, -5),
                spatters(64, 298, ink),
                title(180, 285, 33, paper, 'brush'),
                stamp(306, 288),
                emblem(53, 292, verm, paper, 21, 'kai'),
                info(180, 389, ink, 'song', 19, 32, verm),
                geese(226, 473, ink),
                rocks(-10, 451, 0.68, ink),
            );
        }
    }

    // 04. A bronze mask in relief. The two eyes, horns and teeth are one mirrored casting.
    if (id === 4) {
        const dark = '102421',
            oxide = '467c69',
            jade = '86bd99',
            gold = 'd7b46b';
        defs +=
            grad('bronze', ['7a5635', 'e3c88a', 'b78a52', '907044', 'dabe81'], 0.7, 1) +
            grad('patina', ['2f5e50', '122622', '173833', '0a1718', '244638']);
        const b = 'url(#bronze)';
        const keyfret = (n, c) => repeat(n, (i) => at(i * 23, 0, l('M0 0H19V14H5V6H13V9 M0 0V19H23V0', c, 2.3)));
        const face = (x, y, z) =>
            at(
                x,
                y,
                group(
                    'translate(-180 0)',
                    mirror(
                        p(
                            'M177 -17H160L150 -30H128L113 -17V-7H122L128 -20H146L155 -10H138L132 0H148L169 10V26H177Z',
                            b,
                        ) +
                            p('M161 13L147 4H111L104 -9L90 -12L101 10L123 16L138 26L161 22Z', b) +
                            dot(144, 13, 12, dark, gold, 2) +
                            dot(144, 13, 6, jade) +
                            dot(145, 12, 3, dark) +
                            l('M168 31H150V42H161V37M143 31L121 21H109V28H122M119 -14L107 -23H89V-17', b, 3) +
                            p('M175 33H168V49L158 54L175 51Z', b) +
                            p('M137 33L132 47L144 37Z', gold),
                    ),
                ) + box(-1, -23, 2, 63, jade),
                0,
                z,
            );
        const grain = repeat(1200, () =>
            dot(
                random() * 360,
                random() * 512,
                random() ** 3 * 2.2,
                random() > 0.54 ? jade : '050d09',
                'none',
                0,
                random() * 0.22,
            ),
        );
        clip = p('M22 5H338L355 22V490L338 507H22L5 490V22Z', 'fff');
        base('url(#patina)');
        add(grain, box(11, 11, 338, 490, 'none', 8, b, 2));
        if (v === 1) {
            add(
                at(19, 17, keyfret(14, b)),
                title(180, 63, 34, cream, 'mark'),
                text(cost, 47, 60, 36, gold, 'roman'),
                text(type, 303, 61, 15, gold, 'kai'),
            );
            art(22, 88, 316, 213);
            add(
                box(21, 87, 318, 215, 'none', 1, b, 3),
                face(180, 308, 0.83),
                info(180, 412, cream, 'kai', 20, 30, gold),
                at(19, 469, keyfret(14, b)),
            );
        } else if (v === 2) {
            art(17, 18, 326, 258, p('M17 18H343V257H17Z', 'fff'));
            add(
                rule(253, b, 17, 343, 3),
                box(17, 255, 326, 62, dark),
                rule(317, b, 17, 343, 1.6),
                mirror(p('M17 238L31 253L17 268Z', b)),
                title(180, 284, 30, cream, 'mark'),
                emblem(51, 284, b, dark, 21, 'roman'),
                vertical(312, 274, 17, gold, 'kai', 3, type),
                info(180, 377, cream, 'song', 18, 28, 'e3c685'),
                face(180, 452, 0.79),
                mirror(at(21, 452, keyfret(3, b))),
            );
        } else {
            add(mirror(at(34, 29, keyfret(20, b), 90, 0.98)), face(180, 46, 0.88));
            art(38, 99, 284, 178, p('M38 99H115L180 103L245 99H322V277H38Z', 'fff'), dark, 0, 18.5);
            add(
                l('M38 99H115L180 110L245 99H322V277H38Z', b, 2.5),
                dot(180, 278, 25, dark, b, 3),
                text(cost, 180, 277, 33, gold, 'roman'),
                title(180, 333, 32, gold, 'mark'),
                info(180, 406, cream, 'kai', 19, 28, 'a8dec2', 'middle', 269),
                rule(465, b, 40, 320),
                box(148, 451, 64, 30, dark, 2, gold, 1),
                text(type, 180, 465, 17, gold, 'mark'),
            );
        }
    }

    // 05. Comic inks, halftone screens and deliberately misregistered colour plates.
    if (id === 5) {
        const k = '121222',
            y = 'ffdc29',
            r = 'f43638',
            w = 'fff8df',
            a = '33e3f6';
        const speed = (x, z, n, c) =>
            repeat(n, (i) => at(x, z, p(`M${random() * 150 + 124} 0L551 -${random() * 24}V6Z`, c), (i * 360) / n));
        const print = (x, z, n, m, c) =>
            repeat(n, (i) => repeat(m, (j) => dot(x + i * 8 + (j % 2) * 4, z + j * 8, 3.65 * (1 - j / m), c)));
        const caption = (x, z, t, fg, outline, offset, angle, size = 38) =>
            at(
                x,
                z,
                group(
                    'skewX(-12)',
                    text(t, 3, 5, size, offset, 'hei', 'middle', `stroke="#${outline}" stroke-width="7"`) +
                        text(t, 0, 0, size, fg, 'hei', 'middle', `stroke="#${outline}" stroke-width="7"`) +
                        text(t, 0, 0, size, fg, 'hei', 'middle', `stroke="#${fg}" stroke-width="1.65"`),
                ),
                angle,
            );
        const burst = (x, z, bg) =>
            at(
                x,
                z,
                p(
                    repeat(
                        24,
                        (i) =>
                            (i ? 'L' : 'M') +
                            pt(
                                Math.cos((i * Math.PI) / 12) * (i % 2 ? 27 : 43),
                                Math.sin((i * Math.PI) / 12) * (i % 2 ? 27 : 42),
                            ),
                    ) + 'Z',
                    bg,
                    k,
                    4,
                ) + text(cost, 0, -3, 43, k, 'impact'),
            );
        clip = box(4, 4, 352, 504, 'fff', 4);
        if (v === 1) {
            base(y);
            add(print(2, 0, 47, 16, r));
            art(8, 62, 344, 277, p('M7 96L354 62V286L7 339Z', 'fff'));
            add(
                l('M7 96L354 62V286L7 339Z', k, 6),
                caption(208, 61, name, w, k, r, -6, 36),
                burst(52, 67, a),
                p('M-1 369L362 302V525H0Z', w, k, 5),
                at(266, 313, box(-45, -19, 90, 38, k) + text(type, 0, 0, 21, y, 'hei'), -9),
                info(180, 415, k, 'sans', 19, 30, 'c5262a'),
                print(0, 487, 45, 3, k),
            );
        } else if (v === 2) {
            base(k);
            art(6, 6, 348, 305);
            add(
                speed(180, 163, 96, w),
                p('M-4 288L360 213V511H-4Z', k),
                p('M0 320L360 257V505H0Z', r),
                print(0, 306, 46, 24, 'a11128'),
                caption(214, 258, name, y, k, r, -10, 37),
                burst(54, 275, y),
                p('M23 335L337 307V459L318 447L313 478L288 456L23 470Z', w, k, 5),
                info(184, 395, k, 'sans', 18, 29, 'cd3133', 'middle', 278),
                at(282, 319, box(-40, -16, 80, 32, k) + text(type, 0, 0, 18, w, 'hei'), -5),
            );
        } else {
            base('fff9e7');
            add(
                box(12, 12, 336, 488, 'none', 0, k, 4),
                box(15, 13, 330, 34, k),
                micro('SUNQIAN  COMICS', 30, 29, w, 13, 'start'),
                micro('VOL. ' + no, 327, 29, y, 13, 'end'),
            );
            art(17, 52, 325, 269, p('M16 52H342V282L16 320Z', 'fff'));
            add(
                p('M230 322L352 289V490H230Z', a),
                print(232, 326, 14, 18, k),
                p('M15 328L342 284V492H15Z', w, k, 4),
                caption(151, 300, name, w, k, '1ea1bd', -7, 35),
                at(304, 324, box(-29, -22, 58, 44, y, 0, k, 4) + text(cost, 0, -3, 39, k, 'impact'), -5),
                info(36, 404, k, 'sans', 18, 29, 'c32320', 'start', 288),
                box(26, 460, 91, 28, k),
                text(type, 72, 474, 17, w, 'hei'),
                stars(279, 474, k, 20, 7),
            );
        }
        add(box(6, 6, 348, 500, 'none', 3, k, 6));
    }

    // 06. Backlit paper theatre with overlapping wings and pierced floral pendants.
    if (id === 6) {
        const ox = '5a111b',
            c = 'a52122',
            light = 'e54c2d',
            buff = 'ffda90',
            iv = 'fff0c0';
        defs +=
            grad('ember', ['8c1521', 'dd3920', 'a01f17', '6b0c19']) + grad('glow', ['fff6ce', 'fbd394', 'dc713f']);
        const sprig = (x, y, a, k, col) =>
            at(
                x,
                y,
                l('M0 3Q14 -39 11 -94M10 -44Q-22 -44 -27 -78M12 -61Q28 -68 32 -87', col, 3) +
                    repeat(7, (i) =>
                        at(
                            i < 4 ? 8 : 0,
                            -22 - i * 10,
                            p('M1 2Q-22 4 -32 -21Q-12 -20 1 2Z', col),
                            i < 4 ? i * 21 : i % 2 ? 104 : 12,
                            0.58 + i * 0.059,
                        ),
                    ),
                a,
                k,
            );
        const blossom = (x, y, r, color, inner) =>
            at(
                x,
                y,
                repeat(5, (i) =>
                    at(
                        0,
                        0,
                        p('M0 0C-14 -7 -12 -23 -4 -20L0 -17L4 -20C12 -23 14 -7 0 0Z', color) +
                            p('M0 -3L-3 -12L0 -10L3 -12Z', inner),
                        i * 72,
                    ),
                ) + dot(0, 0, 4, inner),
                14,
                r / 20,
            );
        function lamp(x, y, k) {
            return at(
                x,
                y,
                l(y > 200 ? 'M0 -23V40' : 'M0 -60V40', buff, 1.4) +
                    p('M-11 -22Q-31 0 -11 22H11Q31 0 11 -22Z', light, buff, 2) +
                    box(-12, -26, 24, 6, ox, 1, buff) +
                    box(-12, 20, 24, 6, ox, 1, buff) +
                    l('M-9 -19Q-18 0 -9 19M9 -19Q18 0 9 19', buff, 1) +
                    text(cost, 0, -2, 26, iv, 'song') +
                    p('M0 28L-5 49H5Z', buff),
                0,
                k,
            );
        }
        const stage = mirror(
            sprig(0, 524, 44, 0.9, ox) +
                sprig(12, 522, 77, 0.89, c) +
                blossom(31, 480, 24, light, buff) +
                blossom(67, 496, 14, ox, buff),
        );
        const banner = mirror(
            p('M0 0H182V20Q84 14 57 112L39 105L46 119L9 133L0 129Z', ox) +
                p('M0 0H180Q66 27 32 91L0 111Z', c) +
                p('M0 0H145Q66 16 0 84Z', light) +
                blossom(30, 39, 17, buff, c),
        );
        if (v === 1) {
            base('url(#ember)');
            art(13, 9, 334, 252);
            add(
                banner,
                l('M15 112V238Q180 293 345 238V112', buff, 2),
                p('M4 226Q180 283 356 226V531H4Z', ox),
                p('M4 236Q180 291 356 236V524H4Z', 'url(#glow)'),
                box(54, 236, 252, 51, c, 6, ox, 4),
                title(180, 260, 32, iv, 'mark'),
                lamp(42, 100, 0.95),
                text(type, 180, 314, 17, ox, 'song'),
                mirror(blossom(133, 313, 9, c, buff)),
                info(180, 388, ox, 'song', 18, 31, c),
                stage,
            );
        } else if (v === 2) {
            base('url(#ember)');
            const arch =
                'M34 248V118Q56 115 62 90Q70 27 180 19Q290 27 298 90Q304 115 326 118V248Q280 296 180 297Q80 296 34 248Z';
            art(34, 18, 292, 280, p(arch, 'fff'), ox, index === 1 ? 36 : index === 0 ? 35 : 0);
            add(
                l(arch, ox, 12),
                l(arch, buff, 2),
                mirror(
                    blossom(37, 47, 23, buff, c) +
                        sprig(59, 47, 74, 0.48, ox) +
                        sprig(13, 181, 17, 0.76, ox) +
                        blossom(23, 181, 13, buff, c),
                ),
                lamp(35, 109, 0.93),
                box(69, 268, 222, 57, ox, 2, buff, 1.6),
                title(180, 294, 32, iv, 'mark'),
                mirror(p('M70 275L49 266L54 290L42 312L69 309Z', ox, buff, 1.1) + blossom(59, 290, 9, light, buff)),
                info(180, 386, iv, 'song', 19, 29, buff),
                mirror(sprig(11, 509, 18, 0.93, ox) + sprig(50, 502, 51, 0.72, ox) + blossom(39, 466, 21, c, buff)),
                stage,
                text(type, 180, 472, 18, buff, 'song'),
                mirror(blossom(134, 472, 10, buff, c)),
            );
        } else {
            base('url(#glow)');
            art(12, 13, 336, 270, p('M14 14H346V207Q307 313 179 279Q82 319 14 209Z', 'fff'));
            add(
                banner,
                mirror(
                    sprig(10, 292, 1, 1.23, c) +
                        sprig(23, 309, 29, 1.09, ox) +
                        blossom(33, 260, 25, light, buff) +
                        blossom(67, 278, 15, c, buff),
                ),
                lamp(180, 257, 0.95),
                title(180, 328, 35, ox, 'mark'),
                info(180, 407, ox, 'kai', 20, 29, c),
                p('M0 447Q75 465 115 465T180 453Q212 471 245 465T360 447V525H0Z', c),
                stage,
                text(type, 180, 484, 17, iv, 'song'),
            );
        }
        add(box(9, 9, 342, 494, 'none', 7, ox, 9), box(14, 14, 332, 484, 'none', 4, buff, 1.3));
    }

    // 07. Astronomical plates. All graduations are radial, including the phases of the moon.
    if (id === 7) {
        const navy = '0d1428',
            brass = 'e6bd75',
            milk = 'fff4d2',
            periwinkle = '9bbbfb';
        defs +=
            grad('ether', ['151938', '273669', '151933', '080f24']) +
            grad('rim', ['916140', 'ffe6ae', 'a7774c', 'f6d38e'], 1, 0.6);
        const rim = 'url(#rim)';
        const dial = (x, y, r, n) =>
            at(
                x,
                y,
                ring(0, 0, r, rim, 1.7) +
                    ring(0, 0, r - 13, brass, 0.6) +
                    repeat(n, (i) =>
                        at(
                            0,
                            0,
                            l(
                                `M0 -${r - 1}v${i % 6 === 0 ? 11 : i % 3 === 0 ? 7 : 3}`,
                                i % 6 ? brass : milk,
                                i % 6 ? 0.76 : 1.8,
                            ),
                            (i * 360) / n,
                        ),
                    ),
            );
        const moon = (x, y, scale = 1) =>
            at(
                x,
                y,
                repeat(7, (i) =>
                    at(
                        (i - 3) * 29,
                        0,
                        ring(0, 0, 7, brass, 1) +
                            (i === 3
                                ? dot(0, 0, 7, milk)
                                : p(`M0 -7 A7 7 0 0 1 0 7 Q${(Math.abs(i - 3) - 2) * 10} 0 0 -7`, brass)),
                        i > 3 ? 180 : 0,
                    ),
                ),
                0,
                scale,
            );
        const compass = (x, y, k) =>
            at(
                x,
                y,
                ring(0, 0, 21, brass) +
                    repeat(8, (i) => at(0, 0, p('M-6 -6L0 -31L6 -6Z', rim), i * 45, i % 2 ? 0.78 : 1)) +
                    dot(0, 0, 16, navy, brass, 1.6) +
                    text(cost, 0, -2, 22, milk, 'roman'),
                0,
                k,
            );
        const filigree = mirror(
            l('M23 72Q22 25 68 22 M25 28Q72 19 39 48T30 108', brass, 0.9) + star(23, 24, 10, milk),
        );
        base('url(#ether)');
        add(
            repeat(260, (i) =>
                dot(
                    random() * 360,
                    random() * 512,
                    0.24 + random() ** 4 * 1.15,
                    i % 2 ? milk : periwinkle,
                    'none',
                    0,
                    random() * 0.8,
                ),
            ),
            box(14, 14, 332, 484, 'none', 96, rim, 1.2),
            filigree,
        );
        if (v === 1) {
            add(dial(180, 162, 149, 144));
            art(46, 28, 268, 268, dot(180, 162, 134, 'fff'), navy, index === 1 ? 40 : 0);
            add(
                ring(180, 162, 134, brass, 1.25),
                compass(180, 293, 1.07),
                title(180, 345, 32, milk),
                info(180, 409, milk, 'song', 17.5, 26, periwinkle),
                mirror(rule(469, brass, 55, 145)),
                text(type, 180, 469, 16, brass),
            );
        } else if (v === 2) {
            add(title(180, 51, 31, milk), moon(180, 82, 0.84));
            const arch = 'M19 263V157Q180 63 341 157V263Q178 353 19 263Z';
            art(17, 109, 326, 199, p(arch, 'fff'));
            add(
                l(arch, rim, 2),
                l('M19 256Q180 340 341 256M19 271Q180 362 341 271', brass, 1),
                l('M18 148Q180 54 342 148', brass, 1),
                compass(180, 309, 1.18),
                info(180, 398, milk, 'song', 19, 29, brass),
                text(type, 180, 465, 17, periwinkle),
                mirror(star(133, 465, 6, brass)),
            );
        } else {
            art(5, 4, 350, 270, p('M0 0H360V183Q180 333 0 183Z', 'fff'));
            add(
                l('M0 182Q180 334 360 182', rim, 2),
                dial(180, -38, 305, 216),
                moon(180, 297, 0.86),
                mirror(rule(297, brass, 38, 76, 0.7) + star(37, 297, 4, milk)),
                title(180, 340, 32, milk),
                compass(180, 247, 1.14),
                info(180, 409, milk, 'song', 18.5, 29, periwinkle),
                text(type, 180, 475, 15, brass),
                mirror(rule(475, brass, 80, 139, 0.8) + star(79, 475, 4, brass)),
                box(10, 10, 340, 492, 'none', 10, rim, 1.3),
            );
        }
    }

    // 08. Underglaze blue, plum branches and lotus cartouches on porcelain.
    if (id === 8) {
        const cobalt = '12367a',
            blue = '255fa3',
            azure = '538cc8',
            white = 'fbf9ec',
            ink = '10284a';
        defs +=
            grad('glaze', ['c2dfec', 'f9fbf6', 'fffef3', 'eff7fa', 'afcfe7'], 1, 0.28) +
            grad('petal', ['f4faf4', '79b4da', '1957a0']) +
            grad('leaf', ['28538c', '4c96b9', '133b77'], 0.7, 0.9);
        const floret = (x, y, z, angle) =>
            at(
                x,
                y,
                repeat(8, (i) =>
                    at(
                        0,
                        0,
                        p('M0 2Q-15 -6 -9 -23Q-4 -22 0 -28Q4 -22 9 -23Q15 -6 0 2Z', 'url(#petal)', cobalt, 1) +
                            l('M0 0V-22M-2 -4L-7 -18M2 -4L7 -18', blue, 0.66),
                        i * 45,
                    ),
                ) +
                    repeat(6, (i) =>
                        at(
                            0,
                            0,
                            p('M0 0Q-11 -5 -5 -13L0 -17L5 -13Q11 -5 0 0Z', white, cobalt, 1.3) +
                                p('M0 0L-4 -10L0 -7L4 -10Z', azure),
                            i * 60 + 15,
                        ),
                    ) +
                    dot(0, 0, 5, cobalt) +
                    repeat(9, (i) => at(0, 0, dot(0, 7, 1.1, cobalt), 40 * i)),
                angle,
                z,
            );
        const leaf = (x, y, r, k) =>
            at(
                x,
                y,
                p('M0 0Q-26 -11 2 -43C-4 -26 25 -20 0 0Z', 'url(#leaf)', cobalt, 1) +
                    l('M0 0Q-4 -15 2 -37M-1 -8L-8 -17M-1 -11L7 -22', white, 0.84),
                r,
                k,
            );
        const branch =
            l(
                'M-10 352Q46 381 26 420T90 487Q101 490 118 478Q87 465 85 456 M58 472Q80 477 101 511 M35 427Q15 457 -5 461',
                blue,
                2.5,
            ) +
            leaf(28, 413, -27, 0.86) +
            leaf(34, 453, -95, 0.89) +
            leaf(77, 479, 19, 1) +
            leaf(78, 476, 144, 0.88) +
            leaf(100, 486, 107, 1.17) +
            leaf(40, 465, 213, 1.15) +
            leaf(29, 391, -75, 0.64) +
            floret(32, 437, 1.02, -18) +
            floret(66, 479, 0.88, 10) +
            floret(115, 481, 0.56, -16);
        const braid = (y) =>
            repeat(18, (i) => at(i * 20, y, l('M0 0Q10 -20 20 0M3 1Q10 -12 17 1', blue, 1.5) + dot(10, -1, 2, blue)));
        const seal = (x, y, str) =>
            at(
                x,
                y,
                box(-13, -23, 26, 46, cobalt, 2) +
                    box(-11, -21, 22, 42, 'none', 2, white, 0.95) +
                    vertical(0, -9, 16, white, 'mark', 2, str),
            );
        const token = (x, y) =>
            dot(x, y, 24, white, cobalt, 2.4) + ring(x, y, 20, blue) + text(cost, x, y - 2, 31, cobalt, 'num');
        base('url(#glaze)');
        add(box(11, 11, 338, 490, 'none', 12, cobalt, 3), box(16, 16, 328, 480, 'none', 9, azure));
        if (v === 1) {
            const win =
                'M27 85Q27 50 64 50Q113 50 123 34H237Q247 50 296 50Q333 50 333 85V220Q333 255 298 255H248Q224 255 212 272H148Q136 255 112 255H62Q27 255 27 220Z';
            art(27, 34, 306, 238, p(win, 'fff'));
            add(
                l(win, cobalt, 3),
                floret(45, 47, 0.83, 15),
                floret(314, 47, 0.83, 15),
                token(180, 265),
                title(180, 320, 33, cobalt, 'song'),
                info(180, 393, ink, 'song', 18, 29, blue),
                mirror(branch),
                seal(180, 462, type),
            );
        } else if (v === 2) {
            add(braid(30), title(180, 63, 32, cobalt, 'kai'), floret(43, 60, 0.69, 9), floret(317, 60, 0.69, 9));
            art(22, 91, 316, 220, box(22, 91, 316, 220, 'fff', 82));
            add(
                box(22, 91, 316, 220, 'none', 82, cobalt, 3),
                box(26, 95, 308, 212, 'none', 78, white, 1.1),
                token(180, 309),
                info(180, 392, ink, 'kai', 19, 29, blue),
                mirror(branch),
                text(type, 180, 470, 18, cobalt, 'song'),
            );
        } else {
            art(26, 34, 256, 256, dot(154, 162, 128, 'fff'));
            add(
                ring(154, 162, 131, cobalt, 3),
                ring(154, 162, 127, white, 1.6),
                vertical(306, 69, 29, cobalt, 'song', 4),
                seal(306, 287, type),
                token(155, 294),
                info(180, 380, ink, 'song', 18, 29, blue),
                branch,
                at(241, 41, leaf(0, 0, 101, 1.14) + floret(0, 0, 0.95, 15)),
                floret(287, 32, 0.61, 10),
                braid(487),
            );
        }
    }

    return finish();
}

// Keep the same illustration order and crop on re-export. Empty plates retain the
// translucent effects over the artwork but omit text and the source images.
async function run() {
    fs.mkdirSync(output, { recursive: true });
    const ids = process.argv.slice(2).map(Number);
    for (const i of ids.length ? ids : [1, 2, 3, 4, 5, 6, 7, 8]) {
        for (let v = 1; v <= 3; v++) {
            for (const j of [0, 1, 2, 3]) {
                const file = i + '-' + v + '-' + j,
                    src = design(i, v, j);
                await sharp(Buffer.from(src))
                    .webp({ quality: 95, effort: 3 })
                    .toFile(path.join(output, file + '.webp'));
            }
            const blank = design(i, v, 1, true);
            await sharp(Buffer.from(blank))
                .png()
                .toFile(path.join(output, i + '-' + v + '.png'));
        }
        console.log('Rendered direction', i);
    }
}
if (require.main === module) run();
module.exports = {
    design, cards, output,
    drawing: { at, box, dot, grad, group, l, mirror, p, pt, repeat, ring, rng, star },
};
