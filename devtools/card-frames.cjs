// Run with Node.js and sharp. Drawing units match the 300 x 422 NCard face.
// The origin is on the top edge, halfway across. Keep the aperture transparent.
const sharp = require('sharp');
const path = require('node:path');
const palettes = [
    // name, highlight, light, enamel, shade
    ['Basic',    '#faf3ff', '#e7bcff', '#bf68ff', '#6624d6'],
    ['Common',   '#ffffff', '#d6e6fa', '#8698b2', '#263349'],
    ['Uncommon', '#ecffff', '#8effff', '#23d9fd', '#216add'],
    ['Rare',     '#fffce2', '#ffe898', '#ffb433', '#d35427'],
];

function frame(rank) {
    const [, white, light, accent, shade] = palettes[rank-1];
    const steel = rank === 2;
    const ice = rank === 3;
    const amber = rank === 4;
    // Split the reflections sharply between polished edges and recessed steel.
    const chrome = [shade,accent,light,white,'#9cacc3','#435167','#70859d',white,light,shade];
    const trim = [
        [shade,accent,white,light,shade],
        chrome,
        ['#245ed6','#5ce7ff','#e2ffff','#73eaff','#389eef','#b3fbff','#3079df'],
        ['#963d1b','#ec8120','#ffce50','#fff2ac','#ffbd38','#d76015','#ffcc58'],
    ][rank-1];
    const plaque = [
        [white,light,accent],
        ['#8393ac','#dae6f3',white,'#b3c1d3','#eef7ff'],
        ['#f2ffff','#bbf7ff','#80e6ff','#57cefa','#248de4'],
        ['#fff6c4','#ffe694','#ffcf56','#f9a524','#d86914'],
    ][rank-1];
    const ink = '#0b0816';
    const fill = c => c.startsWith('#') || c === 'none' ? c : 'url(#'+c+')';
    const stops = colors => colors.map((c, i) =>
        `<stop offset="${i/(colors.length-1)}" stop-color="${c}"/>`).join('');
    const ramp = (id, colors, x=0, y=1) =>
        `<linearGradient id="${id}" x2="${x}" y2="${y}">${stops(colors)}</linearGradient>`;
    const glow = (id,c) => `<radialGradient id="${id}"><stop stop-color="${c}"/>
        <stop offset="1" stop-color="${c}" stop-opacity="0"/></radialGradient>`;
    const p = (d, c, s='none', w=1, a=1) =>
        `<path d="${d}" fill="${fill(c)}" stroke="${fill(s)}" stroke-width="${w}" opacity="${a}"/>`;
    const line = (d, c, w=1, a=1) => p(d,'none',c,w,a);
    const oval = (x,y,rx,ry,c,a=1) =>
        `<ellipse cx="${x}" cy="${y}" rx="${rx}" ry="${ry}" fill="${fill(c)}" opacity="${a}"/>`;
    const pair = shapes => shapes+'<g transform="scale(-1 1)">'+shapes+'</g>';
    const star = (x,y,r,c,stretch=1) =>
        `<g transform="translate(${x} ${y}) scale(${r} ${r*stretch})">`+
        p('M0 -1 Q.14 -.14 1 0 Q.14 .14 0 1 Q-.14 .14 -1 0 Q-.14 -.14 0 -1Z',c)+'</g>';
    // Reproducible stars across the silk and a low band of mist.
    let seed = 151;
    const random = () => (seed = seed * 16807 % 2147483647) / 2147483647;
    function dust(count, top, depth, opacity) {
        let result = '';
        for (let i=0; i<count; i++) {
            const r = .18+random()**3*.85;
            result += oval(random()*270-135,top+random()*depth,r,r,white,random()*opacity);
        }
        return result;
    }

    const body = 'M-112 6 Q-141 6 -144 33 V389 L-120 413 H120 L144 389 V33 Q141 6 112 6Z';
    const window = 'M-132 70 L-118 56 H118 L132 70 V203 Q101 223 0 231 Q-101 223 -132 203Z';
    let svg = `<svg xmlns="http://www.w3.org/2000/svg" width="900" height="1266" viewBox="-150 0 300 422"
        stroke-linejoin="round"><defs>
        ${ramp('edge',[light,shade,accent,white,shade,light,accent,shade,white],.35,1)}
        ${ramp('silk',['#160c2e','#0b0815','#190e32','#0d0819','#0b0913','#261049'])}
        ${ramp('violet',['#34127a','#8040ff','#d592ff','#8325ff','#5212b4'],1,.2)}
        ${ramp('flare',['#5411cc','#a83bff','#f1d7ff','#9c40ff','#320b87'],.6,1)}
        ${ramp('alloy',trim,1,.35)}
        ${ramp('gem',rank===1 ? [white,light,accent,shade] : trim,rank===1 ? 0 : .38)}
        ${ramp('glass',plaque)}
        ${ramp('socket',['#151028','#100a20',shade],0,1.36)}
        ${ramp('night',['#35215a','#110825','#0e0919','#2c1055'],1,0)}
        ${ramp('veil',['#09061900','#090619bb'])}
        ${glow('uv','#8b23ff')}${glow('light',accent)}${glow('snow',white)}
        <clipPath id="cut"><path d="${body} ${window}" clip-rule="evenodd"/></clipPath>
        </defs>`;
    svg += `<g clip-path="url(#cut)">`+
        p(body,'silk') + oval(0,224,180,77,'uv',.45)+oval(0,15,160,56,'uv',.47)+
        oval(0,370,185,52,'uv',.21) + dust(120,7,50,.8) + dust(150,240,160,.42);
    // Engraved celestial chart. Restrict contrast behind the description.
    for (const radius of [46,69,72,108,112]) {
        svg += `<circle cx="0" cy="310" r="${radius}" fill="none" stroke="#cd96ff"
            stroke-width="${radius===108 ? 2 : .6}" stroke-opacity=".08" stroke-dasharray="${radius===108?'1 4':'none'}"/>`;
    }
    svg += pair(line('M-132 365 Q0 328 132 257 M-90 390 L90 230 M-132 310 H132','#a483ff',.65,.075))+
        star(0,310,45,'#171024',1.18)+
        line('M0 245 V378','#9263c5',.6,.14);
    // Distant peaks in three receding shades.
    svg+='<g opacity=".68" transform="translate(0 60) scale(1 .85)">';
    for (let k=0; k<3; k++) {
        let d='M-137 393';
        for (let x=-137; x<=137; x+=2) {
            const y=376+k*8 - Math.abs(x)*.19 - 5*Math.sin(x*.11+k*7) - 3*Math.sin(x*.27) - random()*4;
            d+=' L'+x+' '+y.toFixed(1);
        }
        svg+=p(d+' L137 399 H-137Z',['#42246c','#2d1754','#190e31'][k]);
    }
    svg += pair(oval(114,365,98,29,'uv',.42)+
        line('M45 380 Q98 364 86 361 T129 349 M75 378 Q131 355 107 354 T138 340','#c57eff',.7,.35))+
        dust(110,350,46,.7) + '</g></g>';
    svg += line(body,ink,6)+line(body,'edge',2.7)+line(window,ink,6)+line(window,'violet',2.2);
    svg += p('M-132 175 H132 V203 Q101 223 0 231 Q-101 223 -132 203Z','veil');

    // Refracted glass spine and tapered brush strokes along the rails.
    svg += pair(
        p('M135 55 L143 38 V185 L135 215Z',steel ? 'gem' : 'violet')+
        p('M142 47 L138 92 L138 167 L142 122Z','#f5daff')+
        p('M132 228 Q144 277 132 385 L142 389 V217Z',steel ? 'gem' : 'violet')+
        p('M142 249 L139 329 L136 349 L139 278Z',light)+
        line('M128 259 L131 267 V336 L128 344','#9953fd',.95,.72)+
        star(131,270,3,light,2)+star(131,333,2,light,2));
    // Crown: the title is centered at y=34 and the energy cup sits at (-134,16).
    svg += p('M-134 63 L-109 15 L0 2 L109 15 L134 63 L95 54 H-95Z','night')+
        pair(p('M0 2 L95 6 L122 18 L85 11 H0Z','violet')+
             p('M0 3 L101 7 L65 8Z',light)+
             p('M35 53 Q98 54 135 25 L133 59 L115 56Z','violet')+
             p('M53 54 Q109 53 135 35 Q110 57 53 54Z',light)+
             line('M19 10 Q63 11 101 17',accent,.9)+
             star(64,13,3,white,1.4)+star(87,44,2,light,1.3))+
        oval(0,8,70,8,'uv',.88)+star(0,8,26,white,.23);
    svg += dust(64,15,36,.48);
    svg += p('M-141 64 L-141 31 Q-138 8 -115 10 L-97 11 Q-130 16 -141 64Z','violet')+
        star(-124,28,11,light,1.5)+star(-124,28,6,white,1.4);

    // The type glyph is drawn separately at (127,31) so each rank needs only one face.
    svg += p('M103 7 L148 3 Q149 47 127 67 Q106 53 103 7Z','socket','alloy',2.2)+
        p('M108 41 Q117 53 127 56 Q139 51 145 36 Q138 56 127 64 Q115 56 108 41Z','gem')+
        p('M111 45 L127 56 L142 43 Q137 52 127 58Z',light);
    if (rank>=2) svg += pair(
        p('M140 80 L149 53 Q149 108 135 134 L139 101 L135 109Z',ink,'edge',1.2)+
        p('M141 84 L148 60 L143 105 L138 121Z','gem')+
        p('M147 70 L143 92 L139 96Z',white));
    if (rank>=3) svg += pair(
        p('M69 8 L104 2 L119 11 L96 9Z','alloy')+
        p('M147 124 L136 159 L139 135Z','gem')+
        p('M144 286 L147 318 L137 354Z','gem'));
    if (rank===4) svg += pair(
        p('M64 13 Q100 15 126 1 L104 21 L87 20 L97 17Z',ink,light,1)+
        p('M78 15 Q104 15 122 4 L102 18Z','alloy')+
        star(104,13,6,white,1.42));

    // Crossover at the lower edge of the illustration, behind the type label.
    svg += pair(
        p('M0 224 Q93 221 145 183 Q144 223 121 247 Q73 234 0 240Z',ink,'violet',1.8)+
        p('M28 237 Q112 230 144 191 Q134 218 120 227 L127 223 Q102 237 28 237Z','flare')+
        p('M52 227 Q114 215 143 192 Q110 226 52 227Z','alloy')+
        p('M55 234 Q110 226 122 220 Q104 235 55 234Z',accent)+
        p('M43 240 Q122 232 136 215 Q112 243 43 240Z',light)+
        p('M37 239 L65 226 L116 223 L84 240Z',steel ? 'alloy' : 'violet')+
        p('M58 237 L102 228 L88 234Z',white)+
        oval(73,230,42,16,'uv',.62)+star(92,228,4,white,1.4));
    if (rank>=3) svg += pair(
        p('M49 227 Q121 216 149 168 Q136 219 49 227Z','alloy',ink,1)+
        p('M80 220 Q126 207 146 176 Q122 212 80 220Z',white)+
        star(127,202,6,white,1.5));
    if (rank===4) svg += pair(
        p('M42 225 Q109 209 126 182 Q122 194 112 203 L129 194 Q105 220 42 225Z','gem',ink,1.3)+
        p('M86 216 Q113 199 113 193 Q111 208 86 216Z',light)+
        p('M88 218 L123 199 L110 212Z',white)+
        p('M71 242 Q130 238 147 211 Q145 236 112 252 L119 244 Q99 247 71 242Z','alloy',ink,1.2)+
        p('M109 243 Q140 226 146 216 L132 238Z',white));
    svg += oval(0,232,101,27,'uv',steel ? .3 : .68)+
        p('M-67 229 L-43 214 H43 L67 229 L43 246 H-43Z',ink,'alloy',1.4)+
        p('M-53 229 L-41 217 H41 L53 229 L41 242 H-41Z','glass')+
        p('M-48 225 L-41 217 H41 L49 225 L37 219 H-37Z',white)+
        pair(star(55,229,5,light,1.6)+star(68,229,3,white,1.6));
    if (steel) svg += pair(
        p('M45 230 L42 217 L53 229 L41 242Z','gem')+
        p('M42 217 H29 L19 242 H25Z',white,'none',0,.5)+
        p('M37 242 H0 L42 239Z','#4a5870')+
        line('M43 215 L64 229 L43 245','alloy',2.6)+
        p('M68 238 L111 225 L86 239Z','gem')+
        line('M66 238 L108 226',white,1.1));
    // Keep inclusions at the ends of the plaque, clear of the type text.
    if (ice) svg += pair(
        p('M25 217 H41 L53 229 L37 226Z',white,'none',0,.48)+
        p('M41 217 L53 229 L41 242 L35 236Z',shade,'none',0,.32)+
        p('M22 241 L38 227 L34 239Z',light,'none',0,.74)+
        line('M27 217 L38 227 L34 235 L43 240 M38 227 L49 225 M34 235 L25 238',white,.95,.78)+
        line('M39 218 L38 227 M47 235 L36 232',white,.6,.68)+
        p('M64 237 L79 226 L104 225 L84 236Z','gem','none',0,.75)+
        p('M67 236 L86 226 L81 234Z',white,'none',0,.7)+
        line('M77 228 L85 234 L94 226 M85 234 L92 234',white,.9,.74)+
        line('M145 76 L141 89 L144 93 L140 107 M141 89 L139 92 M141 365 L133 373 L135 380',white,.85,.75));
    if (amber) svg += pair(
        p('M26 218 Q45 220 37 232 Q33 240 23 241 L41 242 L53 229 L41 217Z','#c5540e','none',0,.34)+
        p('M30 218 Q52 224 36 240 Q58 226 30 218Z','#ffef95')+
        line('M22 241 Q36 240 39 231 T30 218',light,.85,.85)+
        oval(34,229,9,10,'light',.6)+oval(36,225,1.35,1.35,white,.88)+
        oval(33,228,.65,.65,white)+oval(40,233,.85,.85,white,.8)+
        p('M70 238 Q94 225 113 225 Q95 237 70 238Z','alloy','none',0,.87)+
        p('M77 236 Q101 224 109 227 Q100 226 77 236Z',light)+
        oval(93,232,1,1,white)+oval(97,230,.62,.62,white)+
        p('M99 215 Q113 203 120 203 Q112 205 99 215Z',light)+
        p('M110 243 Q135 235 140 225 Q137 236 110 243Z','#ffdb64'));

    // Keep all bright tips outside the text rectangle (x +/-122, y 248..384).
    svg += p('M-141 380 Q0 412 141 380 L136 392 L119 414 H-119 L-136 392Z','night')+
        pair(
            p('M0 417 L-122 415 L-144 389 Q-100 406 0 411Z','violet')+
            p('M0 417 L-119 414 L-83 410Z','alloy')+
            p('M0 401 Q119 393 143 368 L119 400 Q78 409 0 401Z','violet')+
            p('M0 400 Q110 395 141 370 Q117 397 0 400Z',light)+
            p('M56 401 L134 382 L114 396Z','alloy')+
            p('M89 410 Q137 386 145 345 L146 392 L124 415Z',ink,'edge',1.4)+
            p('M98 410 Q135 385 143 356 L138 393 L123 411Z','violet')+
            p('M103 407 Q135 382 142 364 L133 391Z',light)+
            p('M107 408 L133 392 L123 411Z',shade)+
            star(121,399,5,white,1.7));
    if (rank>=2) svg += pair(
        p('M44 410 Q119 394 146 371 Q125 406 44 410Z','alloy',ink,1)+
        p('M88 403 Q127 389 138 379 L120 396Z',white));
    if (rank>=3) svg += pair(
        p('M93 393 Q140 376 146 334 L140 374 L120 389Z','gem',ink,1)+
        p('M103 391 L138 368 L122 386Z',white)+
        star(132,379,6,white,1.6));
    if (rank===4) svg += pair(
        p('M58 396 Q120 389 132 367 L129 381 L140 370 Q126 397 58 396Z','alloy',ink,1)+
        p('M77 395 Q111 390 129 375 L114 390Z',white)+
        p('M47 409 Q106 417 148 382 L127 413 L101 408Z','gem',ink,1)+
        star(104,409,5,white,1.4));
    svg += p('M-88 400 L-45 387 H45 L88 400 L44 414 L0 420 L-44 414Z',ink,'alloy',1.3)+
        pair(p('M0 418 L44 409 L79 399 L36 406Z','violet')+
             p('M41 402 L68 398 L54 402Z',light))+
        oval(0,399,69,17,'light',.48);
    for (let i=0; i<rank; i++) {
        const x=(i-(rank-1)*.5)*21;
        svg += oval(x,399,15,15,'light',.7)+star(x,399,11,ink,1.15)+
            star(x,399,9,'glass',1.18)+star(x,399,4,white,1.3);
    }
    return svg+'</svg>';
}

// Single-ink cutouts echo the swept rails, pointed wings and four-ray stars.
const icons = {
    Attack: `<path transform="translate(.7 -1) rotate(41) scale(.92)" d="M0 -20 L4 -11 L3 4 L0 6 L-3 4 L-4 -11Z
        M-12 2 Q0 12 12 2 L9 8 L2 10 L2 17 L0 20 L-2 17 L-2 10 L-9 8Z"/>`,
    Skill: `<path transform="scale(.89)" fill-rule="evenodd" d="M0 -15 Q6 -10 15 -10 Q14 8 0 17 Q-14 8 -15 -10 Q-6 -10 0 -15Z
        M0 -10 Q1 -2 9 -1 Q1 0 0 10 Q-1 0 -9 -1 Q-1 -2 0 -10Z"/>`,
    Power: `<path transform="scale(.86 .91)" d="M0 -16 Q6 -5 16 1 L13 6 L0 -2 L-13 6 L-16 1 Q-6 -5 0 -16Z
        M0 1 L4 4 L4 12 L0 17 L-4 12 L-4 4Z"/>`,
};
for (const [type, glyph] of Object.entries(icons)) {
    const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="120" height="120"
        viewBox="-20 -20 40 40" fill="white">${glyph}</svg>`;
    sharp(Buffer.from(svg)).png().toFile(path.join(__dirname,'../Presentation/CardFrames',type+'.png'));
}

// The text-energy jue has a long spout, two capped posts and three splayed feet.
// Keep the bright reflections at the sides, away from the game's cost label.
const cup = `<svg xmlns="http://www.w3.org/2000/svg" width="192" height="192" viewBox="0 0 64 64" stroke-linejoin="round">
    <defs>
        <linearGradient id="silver" x2="1" y2=".22">
            <stop stop-color="#a796d2"/><stop offset=".17" stop-color="#fff9ec"/>
            <stop offset=".34" stop-color="#d9c8e8"/><stop offset=".71" stop-color="#aba0cb"/>
            <stop offset=".9" stop-color="#fbf1ef"/><stop offset="1" stop-color="#aa80ff"/>
        </linearGradient>
        <linearGradient id="bronze" x2=".14" y2="1">
            <stop stop-color="#ffda76"/><stop offset=".47" stop-color="#ff9639"/>
            <stop offset="1" stop-color="#b75022"/>
        </linearGradient>
        <linearGradient id="enamel" x2="1" y2="0">
            <stop stop-color="#b47aff"/><stop offset=".22" stop-color="#45206d"/>
            <stop offset=".56" stop-color="#211234"/><stop offset=".82" stop-color="#482478"/>
            <stop offset="1" stop-color="#af70ff"/>
        </linearGradient>
        <g id="post" stroke="#170e25" stroke-width="1.55">
            <path d="M-2.2 5 H2.2 V18 H-2.2Z" fill="url(#silver)"/>
            <path d="M-3.4 4 L0 0 L3.4 4 V8 Q0 9 -3.4 8Z" fill="url(#bronze)"/>
            <path d="M-3.4 5.5 Q0 6.5 3.4 5.5" fill="none"/>
        </g>
    </defs>
    <g stroke="#160b26" stroke-width="2" fill="url(#silver)">
        <path d="M18 39 L25 43 L14 60 Q12 62 13 58Z M45 39 L39 43 L51 60 Q53 62 52 58Z M28 43 H36 L33 62 Q32 64 31 62Z"/>
        <path d="M17 42 L24 45 L22 49 L16 46Z M40 45 L47 42 L48 46 L42 49Z M28 45 H36 L35 51 H29Z" fill="url(#bronze)" stroke-width="1.1"/>
        <path d="M14 14 Q38 23 62 4 Q55 26 31 26Z" fill="url(#bronze)"/>
    </g>
    <path d="M31 18 Q48 17 59 9 Q53 19 36 22Z" fill="#f3deca"/>
    <use href="#post" x="23" y="1"/>
    <use href="#post" x="38" y="4"/>
    <path d="M1.4 17 C6 3 17 11 26 16 Q47 25 62.5 4 C60 19 49 21 48 36 Q49 47 32 48 Q15 47 16 36 C16 25 11 17 1.4 17Z"
          fill="url(#silver)" stroke="#150b24" stroke-width="2.4"/>
    <path d="M2 16 Q6 5 19 13 Q40 26 61 7 Q45 29 22 17 Q10 10 2 16Z" fill="url(#bronze)"/>
    <path d="M3 14 Q8 6 19 13 Q9 9 3 14Z M42 19 Q52 16 61 7 Q55 17 42 19Z" fill="#ffe8a0"/>
    <path d="M5 16 Q11 13 21 19 Q40 30 56 16 Q44 30 47 38 Q32 48 17 38 Q20 23 5 16Z" fill="url(#enamel)"/>
    <path d="M8 17 Q16 18 21 27 L17 24 L18 34 Q16 22 8 17Z M55 18 L44 26 L46 27 L45 35 Q48 22 55 18Z" fill="#e9dcff"/>
    <path d="M15.5 34 Q32 41 48.5 34 L48 39 Q32 47 16 39Z" fill="url(#bronze)" stroke="#582036" stroke-width=".9"/>
    <path d="M16 35 Q32 41 48 35 Q32 44 16 35Z" fill="#ffe696"/>
    <path d="M17 40 Q31 47 47 40 Q34 54 17 40Z" fill="url(#silver)"/>
    <path d="M13 56 L17 47 L18 48Z M51 56 L46 48 L47 47Z M32 62 L32 52 L34 51Z" fill="#9c4dff"/>
</svg>`;
sharp(Buffer.from(cup)).png().toFile(path.join(__dirname,'../Presentation/CardFrames/Cup.png'));

for (let rank=1; rank<=4; rank++) {
    const file = path.join(__dirname,'../Presentation/CardFrames',palettes[rank-1][0]+'.png');
    sharp(Buffer.from(frame(rank))).png().toFile(file);
}
