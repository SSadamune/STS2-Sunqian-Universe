// Assemble a self-contained gallery, two contact sheets and the shortlisted plates.
const fs = require('node:fs');
const path = require('node:path');
const sharp = require('sharp');
const { cards, output } = require('./plates.cjs');
const picks = [
    [
        '银幕票根',
        2,
        '胶片孔只留一排。红色费用和片名并肩，底下的撕口把整张牌变成一张可以收藏的电影票。',
        ['场记板', '电影票', '验讫章'],
    ],
    [
        '折光',
        2,
        '磨砂内页搭在画面上，费用收在右下角。最喜欢月亮完整露出、骑兵身下的水花透进玻璃的那一张。',
        ['窄边玻璃', '悬浮内页', '斜切棱镜'],
    ],
    [
        '雁书',
        2,
        '牌名从右侧起笔，类型藏进朱印，费用落在雁群前方的夕阳里。留白最多，换上孙乾伸手的画尤其舒展。',
        ['横扫飞白', '竖题落款', '圆墨画心'],
    ],
    [
        '错金兽面',
        3,
        '两侧回纹托起顶端的兽面。画窗顺着鼻梁向下折，和下面那枚圆形费用章遥相呼应。',
        ['中梁', '兽足', '冠饰'],
    ],
    [
        '破格连环画',
        2,
        '斜标题接住骑马和箭雨的动势。把正文放进对白框，费用放进爆炸气泡。八套里，这套最有龙套说书的喜感。',
        ['网点头版', '对白框', '漫画封面'],
    ],
    [
        '灯影小戏台',
        2,
        '花枝和拱门围出一座小戏台。牌名写在匾上，开场前先看左边那盏灯笼。赤壁的火光和朱红纸景连成一片。',
        ['帷幕', '花窗戏台', '花灯'],
    ],
    [
        '月相天仪',
        3,
        '把整幅画架在一段弧形刻度上。费用成为指针的轴心，七个月相在下方排开。月夜和赤壁都能保住天空的颜色。',
        ['观星镜', '扇面星图', '月相弧盘'],
    ],
    [
        '釉下青花',
        1,
        '青花枝叶集中在两个底角，画窗上窄下宽，像瓷器上的开光。深蓝题字与白釉留出一段安静的距离。',
        ['海棠开光', '莲瓣口', '团花竖题'],
    ],
];
const key = (i, v, j) => [i + 1, v, j].join('-');
const file = (name) => path.join(output, name);
const pictures = {};
const dir = path.resolve(__dirname, '../../docs/art/card-frames');
async function collect() {
    fs.mkdirSync(dir, { recursive: true });
    for (let i = 0; i < 8; i++)
        for (let v = 1; v <= 3; v++) {
            const prefix = i + 1 + '-' + v;
            const { data, info } = await sharp(file(prefix + '.png'))
                .ensureAlpha()
                .raw()
                .toBuffer({ resolveWithObject: true });
            let transparent = 0,
                solid = 0;
            for (let k = 3; k < data.length; k += 4) {
                transparent += data[k] === 0;
                solid += data[k] === 255;
            }
            if (info.width !== 720 || info.height !== 1024 || transparent < 45000 || solid < 95000)
                throw Error('Check window ' + prefix + ' ' + transparent + ' ' + solid);
            for (let j = 0; j < 4; j++) {
                const id = key(i, v, j);
                const raw = fs.readFileSync(file(id + '.webp'));
                const meta = await sharp(raw).metadata();
                if (meta.width !== 720 || meta.height !== 1024 || !meta.hasAlpha) throw Error(id);
                pictures[id] = raw.toString('base64');
            }
        }
    for (const [i, [name, v]] of picks.entries()) {
        const dest = file('selection/0' + (i + 1) + '-' + name + '-V' + v);
        fs.mkdirSync(dest, { recursive: true });
        fs.copyFileSync(file(i + 1 + '-' + v + '.png'), path.join(dest, '底框.png'));
        for (const [j, [, title]] of cards.entries()) {
            fs.copyFileSync(file(key(i, v, j) + '.webp'), path.join(dest, title + '.webp'));
        }
    }
    const html = fs
        .readFileSync(path.join(__dirname, 'gallery.html'), 'utf8')
        .replace('GALLERY_PAYLOAD', () => JSON.stringify({ picks, cards: cards.map((c) => c[1]), pictures }));
    fs.writeFileSync(file('Sunqian-Atelier.html'), html);
}
async function sheet(all) {
    const w = all ? 368 : 390,
        h = Math.round((w * 512) / 360);
    const cols = all ? 6 : 4,
        rows = all ? 4 : 2;
    const dx = w + 28,
        dy = h + 76,
        width = dx * cols + 36,
        height = dy * rows + 30;
    const cells = [];
    let caption = '';
    for (let i = 0; i < 8; i++)
        for (const v of all ? [1, 2, 3] : [picks[i][1]]) {
            const n = all ? i * 3 + v - 1 : i;
            const x = 32 + (n % cols) * dx,
                y = 26 + Math.floor(n / cols) * dy;
            const src = file(key(i, v, all ? 1 : [0, 1, 0, 2, 1, 3, 1, 3][i]) + '.webp');
            cells.push({ input: await sharp(src).resize(w, h).png().toBuffer(), left: x, top: y });
            const selected = picks[i][1] === v;
            caption += `<g transform="translate(${x + w / 2} ${y + h + 33})" text-anchor="middle">
   <text font-size="21" font-family="Microsoft YaHei" fill="${selected ? '#f6dfb7' : '#adaeb8'}">0${i + 1}　${
       picks[i][0]
   }　·　${all ? picks[i][3][v - 1] : 'V' + v}${all && selected ? '  ◆' : ''}</text></g>`;
        }
    const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}"><rect width="100%" height="100%" fill="#191a21"/>${caption}</svg>`;
    await sharp(Buffer.from(svg))
        .composite(cells)
        .webp({ quality: 96, effort: 4 })
        .toFile(path.join(dir, all ? 'iterations.webp' : 'shortlist.webp'));
}
(async () => {
    await collect();
    await sheet(false);
    await sheet(true);
    console.log('Checked 24 frames and 96 card previews.');
})();
