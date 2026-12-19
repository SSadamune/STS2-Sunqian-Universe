// Run with Node.js and sharp. This overlay is composited over the native full-bleed portrait.
// Coordinates use the same 300 x 422 face as card-frames.cjs, centred on the vertical axis.
const sharp = require('sharp');
const path = require('node:path');
const ink = '#0c071d', ivory = '#fff8dc', silver = '#fffaff';
const paint = c => c.startsWith('#') || c === 'none' ? c : 'url(#'+c+')';
const shape = (d, fill, stroke='none', width=1, opacity=1) =>
    `<path d="${d}" fill="${paint(fill)}" stroke="${paint(stroke)}" stroke-width="${width}" opacity="${opacity}"/>`;
const line = (d, c, w=1, a=1) => shape(d, 'none', c, w, a);
const pair = s => s+'<g transform="scale(-1 1)">'+s+'</g>';
const ellipse = (x,y,rx,ry,c,a=1) =>
    `<ellipse cx="${x}" cy="${y}" rx="${rx}" ry="${ry}" fill="${paint(c)}" opacity="${a}"/>`;
const ramp = (id, colors, x=0, y=1) =>
    `<linearGradient id="${id}" x2="${x}" y2="${y}">` + colors.map((v,i) => {
        const [color,alpha=1,offset=i/(colors.length-1)] = v.split(':');
        return `<stop offset="${offset}" stop-color="${color}" stop-opacity="${alpha}"/>`;
    }).join('')+'</linearGradient>';
const glow = (id,c) => `<radialGradient id="${id}"><stop stop-color="${c}"/>
    <stop offset="1" stop-color="${c}" stop-opacity="0"/></radialGradient>`;
const glint = (x,y,w,h,c=silver) =>
    `<g transform="translate(${x} ${y}) scale(${w} ${h})">`+
    shape('M0 -1 Q.07 -.06 1 0 Q.07 .06 0 1 Q-.07 .06 -1 0 Q-.07 -.06 0 -1Z',c)+'</g>';
const rim = 'M-124 4 H124 Q146 4 146 28 V390 Q146 416 121 416 H-121 Q-146 416 -146 390 V28 Q-146 4 -124 4Z';
let svg = `<svg xmlns="http://www.w3.org/2000/svg" width="1200" height="1688" viewBox="-150 0 300 422" stroke-linejoin="round">
<defs>
${ramp('eclipse',['#0c071d:.98:0','#140d2c:.9:.08','#120922:0:.18','#10091e:0:.538',
    '#130925:.23:.601','#100825:.76:.675','#0a0619:.875:.87','#190c34:1:1'])}
${ramp('shade',['#0a031d:.82:0','#15082b:0:.14','#15082b:0:.86','#0a031d:.82:1'],1,0)}
${ramp('gilt',['#84604a','#eac28a','#fffae7','#c18e54','#ffe09e','#fffff2','#a0755b','#fff2ba'],1,.29)}
${ramp('pearl',['#68519f','#b0a5ff','#fffffa','#ffe3aa','#8667de','#ffeed9','#fcffff','#b995ff','#6d50b7'],1,.31)}
${ramp('rail',['#fffad8','#fff9ef','#8c72c4','#453474','#fff0c8','#b69df3','#f9ffff','#584473','#c79868','#fff9ec','#8c6ce0'],.12,1)}
${ramp('prism',['#6034de','#9456ff','#fcfaff','#c3b1ff','#954afd','#311877','#d7b7ff'],.47,1)}
${ramp('socket',['#503376','#160d2b','#0d071c','#4d20a5'],.25,1)}
${ramp('opal',['#fffcf2','#fff0cc','#e5ceff','#fcf6ff','#b79aea'],.1,1)}
${glow('aura','#7533ff')}${glow('lilac','#ca9eff')}${glow('light','#fff3cc')}
<clipPath id="card"><path d="${rim}"/></clipPath>
</defs>`;
svg += '<g clip-path="url(#card)">'+shape(rim,'eclipse')+shape(rim,'shade')+
    ellipse(0,0,134,54,'aura',.44)+ellipse(0,419,188,60,'aura',.52)+
    pair(ellipse(145,337,43,138,'aura',.45)+ellipse(136,34,65,90,'aura',.45));
// Broken astrolabe rings at the foot of the card. Low contrast behind the rules text.
for (const r of [61,65,79,110,113,136]) {
    svg += `<circle cx="0" cy="402" r="${r}" stroke="#e6d1ff" fill="none" stroke-opacity=".115"
        stroke-width="${r===110?2.7:.54}" stroke-dasharray="${r===110?'1 5':'none'}"/>`;
}
let seed = 719;
const random = () => (seed = seed*16807%2147483647)/2147483647;
for(let i=0;i<240;i++) {
    const x=random()*285-142.5, y=i<80?random()*50:264+random()*151;
    const size=.18+.8*random()**4;
    svg+=ellipse(x,y,size,size,silver,random()*(y>270 && y<372?.23:.69));
}
svg+='</g>';
// A narrow double rail, tapered inlaid blades and a line of light along each side.
svg+=line(rim,ink,7)+line(rim,'rail',4.2)+line(rim,'#442555',1.25)+
    pair(line('M138 31 V376 Q135 407 95 408 H37','gilt',.72,.8)+
    shape('M147 22 L142 82 L145 160 L149 56 Z','pearl',ink,.7)+
    shape('M146 65 L142 81 L145 133Z','prism')+
    shape('M141 49 Q139 95 140 137 L134 87Z','gilt')+
    shape('M145 158 L149 185 L145 207 L141 185Z','pearl',ink,.75)+
    shape('M145 170 L147 185 L145 200 L143 185Z','socket')+
    ellipse(145,185,8,27,'lilac',.92)+glint(145,185,5,13)+
    line('M140 193 Q139 232 132 255 Q139 306 139 358','pearl',.75,.72)+
    shape('M146 207 L141 246 L144 321 L149 283 Z','pearl',ink,.8)+
    shape('M146 231 L144 250 L144 302 L148 281Z','prism')+
    ellipse(144,117,5,35,'lilac',.8)+glint(144,117,4,15)+
    glint(138,332,3,8,ivory));
// The upper arc cups the native flame, leaving space for the title.
svg+=pair(
    shape('M0 10 Q43 9 83 3 Q110 2 130 12 L120 17 Q99 7 75 8 L32 13 Z','pearl',ink,1)+
    shape('M7 11 Q62 12 91 4 L87 8 L107 9 Q84 10 71 13 L29 14Z','prism')+
    shape('M0 14 Q50 17 98 7 Q66 20 0 15Z','gilt')+
    line('M3 8 Q48 1 98 8','gilt',.9)+
    shape('M0 57 Q84 57 135 33 Q112 54 74 57 Q40 60 0 60Z','pearl')+
    shape('M99 49 Q121 43 142 16 L132 46 L103 56 L76 58Z','prism',ink,.7)+
    shape('M0 57 Q68 57 117 47 Q78 59 0 58Z','gilt')+
    line('M0 60 Q96 60 135 38','gilt',.7)+
    ellipse(75,55,36,4,'lilac',.78)+glint(77,55,12,5)+
    shape('M0 13 L19 4 L12 11 L31 9 L0 17Z','gilt',ink,.9)+
    shape('M0 14 L12 8 L7 13 L22 10 L0 16Z','prism'))+
    shape('M-9 8 L0 3 L9 8 L0 17Z','socket','gilt',1.1)+glint(0,10,7,8);
// Power sigil seat, open at the top like the energy cup.
svg+=shape('M103 9 Q126 13 149 3 L146 39 L127 71 Q103 51 103 9Z','gilt',ink,1.8)+
    shape('M105 11 Q128 15 147 6 Q148 39 127 61 Q107 48 105 11Z','socket','pearl',1.35)+
    shape('M108 35 Q126 71 144 35 L127 68Z','prism','gilt',.8)+
    shape('M119 54 L127 59 L135 54 L127 66Z','opal')+glint(127,60,7,8);
// The bright line stays outside the lower row of faces on Sunqian Universe.
svg+=pair(
    line('M141 188 Q138 229 118 268 Q134 306 138 357','gilt',.87,.69)+
    shape('M143 205 Q139 240 126 258 L131 252 L123 275 Q139 260 143 205Z','pearl',ink,.7)+
    shape('M140 229 Q138 251 126 269 L132 251Z','prism')+
    line('M142 233 Q133 265 81 287','pearl',.7,.35)+
    ellipse(137,259,19,47,'aura',.75)+
    ellipse(133,259,9,15,'lilac',.79)+glint(133,259,8,12)+glint(124,267,3,5,ivory)+
    glint(138,281,2.5,4));
// Lower corners sweep into a crescent around the faceted North Star.
svg+=pair(
    shape('M145 300 Q144 375 122 390 Q101 406 12 412 Q103 419 129 415 Q146 412 147 388Z','socket',ink,2)+
    shape('M147 320 Q144 386 125 390 L136 389 Q86 412 16 407 L63 418 L127 415 L147 398Z','pearl',ink,1.2)+
    shape('M149 352 L144 390 L121 408 L130 393 L116 403 L44 414 L124 414 L148 395Z','prism')+
    shape('M149 376 L144 402 L126 417 L86 414 L127 410Z','gilt',ink,.85)+
    shape('M148 380 L140 402 L126 415 L131 400Z','pearl')+
    line('M137 325 Q139 403 17 401','gilt',1.05)+
    shape('M142 367 C116 398 82 392 15 397 C90 399 112 402 142 367Z','gilt')+
    line('M16 405 Q108 376 139 392','pearl',.82,.9)+
    shape('M20 408 Q94 394 143 407 Q102 402 42 414Z','socket','gilt',1)+
    shape('M33 409 L70 403 L104 403 L44 412Z','prism')+
    ellipse(109,395,32,13,'aura',.9)+ellipse(107,394,20,6,'light',.8)+
    glint(108,394,9,6)+glint(122,385,4,6,ivory)+glint(63,397,3.5,4));
svg+=ellipse(0,397,62,27,'aura',.85)+
    shape('M-55 395 Q-20 396 0 383 Q20 396 55 395 Q18 405 0 421 Q-18 405 -55 395Z','socket','gilt',1)+
    pair(shape('M0 420 Q19 393 52 395 Q23 399 13 414Z','pearl')+
        shape('M14 409 L24 401 L39 398 L20 407Z','prism'))+
    ellipse(0,398,21,21,ink)+
    shape('M-16 384 A21 21 0 1 0 16 384 Q21 406 0 415 Q-21 406 -16 384Z','opal','gilt',.9)+
    line('M-15 399 A15 15 0 1 1 15 399','pearl',1.1)+
    ellipse(0,398,18,18,'aura')+
    '<g transform="rotate(-13 0 398)">'+
    line('M-36 398 C-35 390 35 390 36 398 C35 406 -35 406 -36 398Z','gilt',1.2)+'</g>'+
    shape('M0 380 L10 397 L0 415 L-10 397Z','prism','gilt',1.3)+
    shape('M0 382 L0 396 L-8 397Z M0 396 L8 397 L0 413Z','opal')+
    shape('M0 413 L0 396 L-8 397Z M0 396 L8 397 L0 382Z','#a466fb')+
    ellipse(0,397,15,16,'lilac',.6)+glint(0,397,8,10)+glint(0,397,17,2)+
    glint(-22,398,3.5,5,ivory)+glint(23,398,3.5,5,ivory)+glint(34,390,3.5,4,ivory)+'</svg>';
sharp(Buffer.from(svg)).png().toFile(path.join(__dirname,'../Presentation/CardFrames/Ancient.png'));
