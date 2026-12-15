import * as THREE from 'three'
import { box, cylinder, glow, group, lot, mat, rng, rod, spill } from './kit.js'

function paint(width, height, draw) {
  const canvas = document.createElement('canvas')
  canvas.width = width
  canvas.height = height
  draw(canvas.getContext('2d'), width, height)
  const texture = new THREE.CanvasTexture(canvas)
  texture.colorSpace = THREE.SRGBColorSpace
  texture.anisotropy = 4
  return texture
}

// Each map spans a facade. The upper lip holds soot, runoff darkens the
// render underneath and rising damp stains the foot of the wall.
function finish(kind, random) {
  return paint(1024, 512, (c, w, h) => {
    const rect = (color, ...args) => { c.fillStyle = color; c.fillRect(...args) }
    rect('#eeeae3', 0, 0, w, h)
    if (kind === 'blocks') {
      for (let i = 0; i < 6; i++) {
        for (let j = 0; j < 12; j++) {
          const x = j * w / 12, y = i * h / 6
          rect(`rgba(50,39,25,${random() * .22})`, x, y, 85, 85)
          rect('#726c61', x, y, 2.8, 86)
          rect('#fffbed', x + 3, y, 1.6, 85)
          rect('#77746c', x, y, 86, 3)
          rect('#fffef5', x, y + 3, 85, 1.8)
        }
      }
    }
    if (kind === 'wood' || kind === 'fence') {
      if (kind === 'wood') { c.translate(w, 0); c.rotate(Math.PI / 2); c.scale(.5, 2) }
      for (let x = 0; x < w; x += 32) {
        rect(`rgba(87,61,42,${random() * .42})`, x, 0, 32, h)
        rect('#433931', x, 0, 2.2, h)
        rect('#fffaed', x + 2.2, 0, 1, h)
        for (let j = 0; j < 30; j++) {
          rect('#50321928', x + random() * 30, random() * h - 150, random() * 2, 24 + random() * 280)
        }
      }
      c.resetTransform()
    }
    for (let j = 0; j < 420; j++) {
      const x = random() * w, y = random() * 18
      for (let k = 0; k < 9; k++) {
        rect('#261d1307', x + random() * 15, y, 1 + random() * 4, random() ** 2 * 380)
      }
    }
    const shade = c.createLinearGradient(0, 0, 0, h)
    shade.addColorStop(0, '#170e0acc')
    shade.addColorStop(.18, '#1f1d1c15')
    shade.addColorStop(.65, '#1f1d1c00')
    shade.addColorStop(1, '#19170fa8')
    rect(shade, 0, 0, w, h)
    if (kind === 'blocks' || kind === 'fence') {
      for (let j = 0; j < 5000; j++) {
        const x = random() * w
        rect('#3c500e4d', x, h - random() ** 2 * (90 + 68 * Math.cos(x * .02)), random() * 8, random() * 12)
      }
    }
    const image = c.getImageData(0, 0, w, h)
    for (let i = 0; i < image.data.length; i += 4) {
      const n = (random() - .5) * (kind === 'blocks' ? 78 : 44)
      for (let k = 0; k < 3; k++) image.data[i + k] += n
    }
    c.putImageData(image, 0, 0)
  })
}

// Diffuse shadows behind paper and lace. The street-facing lattice is geometry.
function curtain(i, planted = false) {
  const rand = rng(1223 + i)
  return paint(384, 256, (c, w, h) => {
    const x = [56,178,259,113,151,284][i], y = [50,36,118,81,44,96][i]
    const light = c.createRadialGradient(x, y, 9, x, y, i === 4 ? 236 : 320)
    light.addColorStop(0, '#fffdf3')
    light.addColorStop(.38, '#f6eee1')
    light.addColorStop(1, '#604939')
    c.fillStyle = light
    c.fillRect(0, 0, w, h)
    if (planted) {
      c.save()
      c.filter = 'blur(3.4px)'
      c.fillStyle = '#23180673'
      c.fillRect(242, 217, 156, 44)
      c.fillRect(276, 180, 39, 42)
      for (let j = 0; j < 11; j++) {
        const angle = rand() * 2.42 - 1.27
        c.save()
        c.translate(294, 188)
        c.rotate(angle)
        const length = 43 + rand() * 60
        c.fillRect(-1.5, -length, 3, length)
        c.translate(0, -length)
        c.beginPath()
        c.ellipse(0, -4, 9, 22 + 13 * rand(), (rand() - .5) * 1.5, 0, Math.PI * 2)
        c.fill()
        c.restore()
      }
      c.restore()
    } else if (i === 2) {
      c.save()
      c.filter = 'blur(5px)'
      c.fillStyle = '#28170b69'
      c.fillRect(-6, 179, 151, 90)
      for (let j = 0; j < 7; j++) c.fillRect(8 + j * 12, 179, 11, -30 - rand() * 28)
      c.restore()
    }
    c.fillStyle = '#301c12'
    if (i === 1 || i === 5) {
      c.globalAlpha = .27
      for (let y = 0; y < h; y += 9) c.fillRect(0, y, w, 3)
    } else if (i === 3) {
      c.globalAlpha = .2
      for (let x = 0; x < w; x += 48) c.fillRect(x, 0, 2, h)
      for (let y = 0; y < h; y += 42) c.fillRect(0, y, w, 2)
    } else {
      for (let x = 0; x < w; x++) {
        c.globalAlpha = .12 + .1 * Math.sin(x / 5 + Math.cos(x / 23)) + rand() * .06
        c.fillRect(x, 0, 1, h)
      }
    }
    c.globalAlpha = 1
    const shadow = c.createLinearGradient(0, 0, 0, h)
    shadow.addColorStop(0, '#24140988')
    shadow.addColorStop(.14, '#24140900')
    shadow.addColorStop(.7, '#24140900')
    shadow.addColorStop(1, '#24140985')
    c.fillStyle = shadow
    c.fillRect(0, 0, w, h)
  })
}

function surfaces(random) {
  const plaster = finish('plaster', random), timber = finish('wood', random)
  const stain = (color, map, bumpScale = .022) =>
    Object.assign(mat(color), { map, bumpMap: map, bumpScale })
  const panes = [0x455b72, 0x334150, 0xffb660, 0xffd692, 0xff9341, 0xffecd0].map((color, i) => {
    const map = curtain(i)
    return Object.assign(mat(color, .23, .08, color, [.021,.056,1.34,1.1,1.66,.93][i]), { map, emissiveMap: map })
  })
  const leaves = curtain(3, true)
  const shoji = Object.assign(panes[3].clone(), { map: leaves, emissiveMap: leaves })
  const fan = paint(256, 256, c => {
    c.translate(128, 128)
    c.fillStyle = '#d4d1c5'
    c.fillRect(-128, -128, 256, 256)
    c.fillStyle = '#242828'
    c.beginPath(); c.arc(0, 0, 119, 0, 2 * Math.PI); c.fill()
    c.fillStyle = '#494d4a'
    for (let i = 0; i < 3; i++) {
      c.rotate(Math.PI * 2 / 3)
      c.beginPath(); c.ellipse(56, 0, 58, 29, .35, 0, Math.PI * 2); c.fill()
    }
    c.strokeStyle = '#c1c5bb'
    c.lineWidth = 3
    for (let r = 15; r < 122; r += 10) {
      c.beginPath(); c.arc(0, 0, r, 0, 2 * Math.PI); c.stroke()
    }
    c.fillStyle = '#c1c5bb'
    for (let i = 0; i < 8; i++) {
      c.rotate(Math.PI / 4)
      c.fillRect(0, -2, 119, 4)
    }
  })
  const patina = rng(9625)
  const enamel = paint(160, 160, c => {
    c.fillStyle = '#f9f5e9'
    c.fillRect(0, 0, 160, 160)
    for (let j = 0; j < 740; j++) {
      c.fillStyle = j % 2 ? '#341f1316' : '#8a5e2c1b'
      c.fillRect(patina() * 160, patina() ** 3 * 160, 1 + patina() * 2, patina() * 25)
    }
  })
  return {
    detail: rng(78543),
    render: [0xd7caba, 0xede8d9, 0xa1aea9, 0xd2aa84, 0xb5af9f].map(v => stain(v, plaster)),
    wood: [stain(0x91603c, timber), stain(0x725348, timber), stain(0xb2b0a4, timber)],
    blocks: stain(0xb0ac9f, finish('blocks', random), .04),
    fence: stain(0x956545, finish('fence', random)),
    tile: [mat(0x424a55, .41), mat(0x323940, .32), mat(0x5f5148, .39)],
    plaster: mat(0xc8c3b7), cedar: mat(0x5a4032), dark: mat(0x241f1b),
    vent: Object.assign(mat(0xffffff), { map: fan }), panes, shoji,
    bronze: mat(0x473e33, .53, .38), zinc: mat(0x616267, .48, .47),
    steel: mat(0x999a92, .48, .37), stone: mat(0x8a867a),
    mail: [0x9d3927, 0x797c74, 0x355049, 0x494749].map(color =>
      Object.assign(mat(color, .38, .22), { map: enamel })),
    cap: Object.assign(mat(0xaaa699, .43), { map: enamel }),
    post: stain(0x867e71, enamel),
    upright: stain(0xb5b2a5, plaster), slats: stain(0x654c37, timber),
    bulb: mat(0xffc784, .54, 0, 0xffb763, 5)
  }
}

const nameplate = new THREE.PlaneGeometry(.195, .234)
const gable = new THREE.BufferGeometry()
gable.setAttribute('position', new THREE.Float32BufferAttribute([-.5,0,0, .5,0,0, 0,1,0], 3))
gable.setAttribute('uv', new THREE.Float32BufferAttribute([0,0, 1,0, .5,1], 2))
gable.computeVertexNormals()

// Corrugated edge profile and raised courses retain a tiled silhouette
// even at grazing views from the street.
const tiles = new THREE.PlaneGeometry(1, 1, 100, 1).rotateX(-Math.PI / 2)
for (let i = 0; i < tiles.attributes.position.count; i++) {
  tiles.attributes.position.setY(i, [0, .052, .006, -.012][(i % 101) % 4])
}
tiles.computeVertexNormals()

function tiledSlope(slope, m, tile, span, len) {
  box(slope, m.cedar, 0, -.079, len / 2, span, .115, len)
  const skin = new THREE.Mesh(tiles, tile)
  skin.position.z = len / 2
  skin.scale.set(span, 1, len)
  slope.add(skin)
  for (let z = len; z > 0; z -= .31) box(slope, tile, 0, .012, z, span, .034, .042)
  for (const x of [-span / 2, span / 2]) {
    box(slope, tile, x, -.035, len / 2, .105, .184, len)
  }
  for (let j = 0; j < 25; j++) {
    const x = ((j + .25) / 25 - .5) * span
    rod(slope, tile, [x, .007, len - .07], [x, .007, len + .055], .051, 7)
    if (j % 2 === 0) box(slope, m.cedar, x, -.168, len - .395, .068, .086, .673)
  }
  rod(slope, m.zinc, [-span / 2, -.145, len + .035], [span / 2, -.145, len + .035], .066)
}

function roof(root, m, width, depth, eave, rise, tile) {
  const pitch = Math.atan2(rise, width / 2)
  const span = depth + .76, len = Math.hypot(width / 2, rise) + .55
  const ridge = eave + rise
  for (const side of [-1, 1]) {
    const face = group(root, 0, 0, 0, side > 0 ? 0 : Math.PI)
    const end = new THREE.Mesh(gable, m.plaster)
    end.position.set(0, eave, depth / 2)
    end.scale.set(width, rise, 1)
    face.add(end)
    box(face, m.cedar, 0, eave + rise * .46, depth / 2, .1, rise * .92, .12)
    box(face, m.dark, 0, eave + rise * .33, depth / 2 + .063, .93, .31, .04)
    for (let j = 0; j < 4; j++)
      box(face, m.cedar, 0, eave + rise * .33 - .115 + j * .077, depth / 2 + .113, .98, .04, .08, .32)
    for (const x of [-1, 1]) {
      rod(face, m.cedar, [0, ridge, depth / 2], [x * width / 2, eave, depth / 2], .08, 5)
    }
    const slope = group(root, 0, ridge, 0, side > 0 ? Math.PI / 2 : -Math.PI / 2)
    slope.rotateX(pitch)
    tiledSlope(slope, m, tile, span, len)
  }
  box(root, tile, 0, ridge + .048, 0, .22, .16, span)
  rod(root, tile, [0, ridge + .15, -span / 2], [0, ridge + .15, span / 2], .095)
  return { run: .585 * Math.cos(pitch) - .145 * Math.sin(pitch),
    y: eave - .585 * Math.sin(pitch) - .145 * Math.cos(pitch) }
}

function windowBay(root, m, random, x, y, z, w, h, lit, balcony = false) {
  const metal = random() < .7 ? m.bronze : m.steel
  const pane = m.panes[(lit ? 2 : 0) + Math.floor(random() * (lit ? 4 : 2))]
  const frame = group(root, x, y, z)
  box(frame, metal, 0, 0, .024, w + .09, h + .09, .104)
  box(frame, pane === m.panes[3] && y < 2 ? m.shoji : pane, 0, 0, .08, w, h, .015)
  const n = w > 2.3 && m.detail() > .21 ? 4 : 2
  for (let i = 1; i < n; i++) box(frame, metal, w * (i / n - .5), 0, .105, .046, h, .047)
  const sash = m.detail()
  if (sash > .18) box(frame, metal, 0, h * (sash > .68 ? .29 : -.16), .11, w, .038, .03)
  if (w > 1.65 && m.detail() < .58) {
    const side = m.detail() < .5 ? -1 : 1
    const span = lit ? w * .24 : w * .49
    box(frame, m.slats, side * (w - span) / 2, 0, .155, span, h, .04)
    for (const a of [-1, 1])
      box(frame, metal, side * (w - span) / 2 + a * span / 2, 0, .158, .032, h, .051)
  }
  box(frame, metal, 0, -h / 2, .09, w + .16, .078, .19)
  box(frame, metal, 0, h / 2 + .11, .14, w + .27, .061, .34, .12)
  if (lit) spill(frame, 0, 0, .31, 0xffb46a, 1.59 * w, 3.8)
  if (balcony) {
    const base = -h / 2 - .11, edge = w / 2 + .12
    box(frame, metal, 0, base, .47, w + .32, .14, 1.04)
    for (const dy of [.19, 1.07]) box(frame, metal, 0, base + dy, .93, w + .29, .056, .065)
    for (let a = -edge; a <= edge; a += .132) box(frame, metal, a, base + .56, .93, .022, .98, .026)
    for (const a of [-edge, edge]) {
      box(frame, metal, a, base + 1.07, .46, .05, .05, .96)
      box(frame, metal, a, base + .53, .93, .059, 1.06, .059)
      rod(frame, metal, [a, base - .54, .015], [a, base - .06, .87], .04, 5)
      rod(frame, m.steel, [a, base + .87, .93], [a, base + 1.66, .76], .021)
    }
    rod(frame, m.steel, [-edge - .16, base + 1.62, .77], [edge + .16, base + 1.62, .77], .02)
  }
}

function entrance(root, m, gateX, z, lit, canopy) {
  const door = group(root, gateX, 0, z)
  box(door, m.stone, 0, .07, .52, 1.77, .14, .99)
  box(door, m.plaster, 0, .18, .36, 1.62, .12, .79)
  box(door, m.dark, 0, 1.32, .061, 1.52, 2.18, .14)
  const solid = m.detail() < .36
  const bars = solid ? 3 : 5 + Math.floor(m.detail() * 4)
  box(door, lit ? m.panes[m.detail() < .5 ? 2 : 5] : m.panes[0], 0, 1.53, .139, 1.31, 1.56, .018)
  for (let j = -bars; j <= bars; j++) box(door, m.cedar, j * .66 / bars, 1.31, .16, .033, 2.1, .048)
  if (solid) {
    box(door, m.slats, -.34, 1.31, .169, .65, 2.07, .041)
    box(door, m.cedar, .35, .816, .169, .63, 1.08, .041)
  }
  for (const y of [.76, 2.04]) box(door, m.dark, 0, y, .179, 1.42, .063, .05)
  box(door, m.steel, .09, 1.23, .22, .03, .34, .063)
  if (!canopy) {
    box(door, m.cedar, 0, 2.55, .56, 2.1, .13, 1.24, .15)
    box(door, m.zinc, 0, 2.64, .57, 2.18, .055, 1.29, .15)
  } else {
    box(door, m.cedar, 0, 2.48, .68, 2.08, .10, .16)
  }
  for (const a of [-.91, .91]) {
    box(door, m.cedar, a, 1.36, .17, .105, 2.72, .13)
    rod(door, m.cedar, [a, 2, .18], [a, 2.55, .79], .056, 5)
  }
  const light = lit ? m.bulb : m.plaster
  if (m.detail() < .47) {
    cylinder(door, m.bronze, 0, 2.418, .67, .087, .143, .059, 12)
    cylinder(door, light, 0, 2.332, .67, .098, .087, .115, 12)
  } else {
    box(door, m.bronze, 0, 2.425, .67, .41, .06, .21)
    box(door, light, 0, 2.366, .67, .31, .074, .15)
  }
  if (lit) {
    glow(door, 0, 2.31, .78, 0xffb25f, 1.8, .29)
    spill(door, 0, 2.03, .79, 0xffb667, 6, 4.9)
  }
}

function ac(root, m, x, z, base) {
  const unit = group(root, x, base, z + .26)
  for (const a of [-.28, .28]) {
    box(unit, m.stone, a, .05, 0, .1, .1, .47)
    if (base) rod(unit, m.zinc, [a, -.39, -.26], [a, .02, .15], .024, 5)
  }
  box(unit, m.plaster, 0, .39, 0, .83, .58, .34)
  box(unit, m.vent, -.123, .39, .174, .53, .53, .018)
  box(unit, m.steel, .166, .39, .174, .011, .56, .016)
  box(unit, m.zinc, .283, .56, .18, .153, .045, .019)
  for (let j = 0; j < 9; j++) box(unit, m.zinc, .417, .24 + j * .041, 0, .01, .018, .25)
  const side = Math.sign(x)
  rod(unit, m.steel, [side * .4, .28, 0], [side * .513, .28, -.13], .038)
  rod(unit, m.steel, [side * .513, .28, -.13], [side * .513, 1.45, -.18], .041)
  rod(unit, m.steel, [side * .513, 1.45, -.18], [side * .513, 1.53, -.28], .041)
}

function noticeboard(root, m, x) {
  const board = group(root, x, 1.23, .085)
  const paper = mat(0xffffff, .53)
  paper.map = paint(1024, 600, c => {
    c.textAlign = 'center'
    c.fillStyle = '#2e5b52'
    c.fillRect(0, 0, 1024, 600)
    c.fillStyle = '#edeadd'
    c.font = 'bold 48px serif'
    c.fillText('緑ヶ丘二丁目町会　掲 示 板', 512, 68)
    const notes = [
      ['町内清掃', '毎月 第一日曜日', '午前８時　公園集合', '軍手をご持参ください', '#317450', '#eeecce'],
      ['夏 祭 り', '八月 三日　土曜日', '午後五時から', '緑ヶ丘公園　盆踊り', '#b53a25', '#ffe7b6'],
      ['資源回収', '毎週 水曜日', '朝８時までに', 'びん・缶は別々に', '#245778', '#dbe9ec']
    ]
    notes.forEach(([title, date, time, note, ink, sheet], i) => {
      c.save()
      c.translate(188 + 323 * i, i === 1 ? 114 : 139)
      c.rotate([-.028, .021, -.015][i])
      c.fillStyle = '#102422aa'
      c.fillRect(-134, 6, 284, 400)
      c.fillStyle = sheet
      c.fillRect(-142, 0, 284, 400)
      c.fillStyle = ink
      c.font = 'bold 54px serif'
      c.fillText(title, 0, 97)
      c.fillRect(-122, 118, 244, 4)
      c.font = 'bold 27px sans-serif'
      c.fillText(date, 0, 186)
      c.fillText(time, 0, 239)
      c.font = '23px sans-serif'
      c.fillText(note, 0, 305)
      c.fillText('緑ヶ丘二丁目町会', 0, 368)
      for (const x of [-119, 119]) {
        c.beginPath(); c.arc(x, 19, 8, 0, 2 * Math.PI); c.fill()
      }
      c.restore()
    })
  })
  for (const a of [-.49, .49]) box(board, m.bronze, a, -.22, -.064, .047, 1.14, .075)
  box(board, m.bronze, 0, 0, 0, 1.33, .794, .076)
  box(board, m.mail[2], 0, .411, .008, 1.42, .036, .235, .17)
  const front = new THREE.Mesh(new THREE.PlaneGeometry(1.264, .74), paper)
  front.position.z = .041
  board.add(front)
}

function frontage(root, m, width, x, id, style) {
  const height = [.99, 1.2, 1.36, .76][style]
  const post = [m.upright, m.post, m.slats][Math.floor(m.detail() * 3)]
  const top = Math.max(1.3, height + .14) + m.detail() * .155
  const cap = post === m.slats ? m.bronze : m.cap
  for (const sign of [-1, 1]) {
    const px = x + sign * .8, end = sign * width / 2
    const mid = (px + end) / 2, length = Math.abs(end - px)
    const wood = style === 2 || (style === 3 && sign === -1)
    box(root, length > 2 ? m.blocks : m.upright, mid, height / 2, -.1, length, height, .17)
    if (wood) box(root, m.fence, mid, height * .64, -.052, length, height * .75, .13)
    box(root, wood ? m.cedar : m.stone, mid, height + .027, -.095, length, .062, .24)
    for (let i = px + sign * 1.57; Math.abs(i) < width / 2 - .23; i += sign * 1.57) {
      box(root, wood ? m.cedar : m.stone, i, height / 2, -.08, .092, height, .26)
    }
    box(root, post, px, top / 2, -.053, .26, top, .281)
    box(root, cap, px, top + .033, -.053, .32, .073, .34)
    box(root, m.stone, px, .091, -.053, .279, .182, .302)
    if (sign === 1) {
      const inset = m.detail() < .37
      const mail = m.mail[(id * 3 + style) % 4]
      const lip = inset ? .113 : .184
      box(root, mail, px, inset ? .967 : .91, lip - .057, inset ? .245 : .323, inset ? .142 : .297, .114)
      box(root, m.dark, px, .991, lip + .003, .211, .027, .012)
      box(root, m.zinc, px, 1.025, lip + .008, .237, .016, .044, .29)
      if (!inset) {
        box(root, m.bronze, px, .857, lip + .004, .122, .048, .011)
        box(root, m.plaster, px, .857, lip + .011, .106, .031, .008)
      }
      box(root, m.steel, px, 1.19, .099, .106, .135, .05)
      box(root, m.dark, px, 1.21, .127, .056, .05, .015)
    } else {
      const plate = mat(0xffffff)
      plate.map = paint(160, 192, c => {
        c.fillStyle = '#e8e3cd'
        c.fillRect(0, 0, 160, 192)
        c.fillStyle = '#282322'
        c.textAlign = 'center'
        c.font = 'bold 54px serif'
        c.fillText(['中村', '加藤', '森', '林', '吉田', '小川', '高橋', '井上'][id % 8], 80, 79)
        c.fillStyle = '#20534c'
        c.fillRect(0, 113, 160, 79)
        c.fillStyle = '#fff'
        c.font = 'bold 43px sans-serif'
        c.fillText('3 - ' + (id + 1), 80, 170)
      })
      box(root, m.bronze, px, 1.121, .105, .211, .25, .04)
      const label = new THREE.Mesh(nameplate, plate)
      label.position.set(px, 1.121, .127)
      root.add(label)
    }
  }
  if (id === 2) noticeboard(root, m, 1.31)
  if (style === 1 || style === 2) {
    const frame = style === 1 ? m.bronze : m.cedar
    for (let j = -9; j <= 9; j++) box(root, frame, x + j * .069, .56, -.11, .031, .91, .035)
    for (const y of [.115, .49, 1.015]) box(root, frame, x, y, -.11, 1.36, .062, .067)
    box(root, m.steel, x + .46, .89, -.052, .033, .166, .067)
  }
}

export function houses(scene) {
  const random = rng(8242), m = surfaces(random), lots = []
  const pick = arr => arr[Math.floor(random() * arr.length)]
  for (const side of [-1, 1]) {
    const edges = side === -1
      ? [-18,-10,-3.1,4.6,13.4,20.1,28.6,36.3,45.1,52.5,59.6,68]
      : [-18,-11,-5,2.3,9.1,16.6,25.8,33.1,39.5,49.2,57.1,66]
    for (let i = 1; i < edges.length; i++) {
      const s = (edges[i] + edges[i - 1]) / 2, width = edges[i] - edges[i - 1]
      const root = lot(scene, s, side, 2.72)
      const z = -1.37 - random() * 1.3, w = width - .86 - random() * .67
      const depth = 5.7 + random() * 1.5, floor = 2.86 + random() * .39, eave = floor + 2.66 + random() * .4
      const sign = random() > .5 ? 1 : -1, gateX = sign * (w / 2 - 1.25)
      const acX = -sign * (w / 2 - .88), raised = random() < .36
      const mid = z - depth / 2
      box(root, m.stone, 0, -.052 + (i % 2) * .004, -5, width + .05, .12, 10)
      box(root, m.fence, 0, 1, -9.81, width + 3.7, 2, .14)
      box(root, m.blocks, -width / 2, .69, -5.4, .14, 1.38, 8.88)
      box(root, m.stone, 0, .175, mid, w + .07, .35, depth + .07)
      const timber = random() < .5
      box(root, pick(timber ? m.wood : m.render), 0, (floor + .31) / 2, mid, w, floor - .31, depth)
      box(root, pick(m.render), 0, (floor + eave) / 2, mid, w, eave - floor, depth)
      box(root, m.cedar, 0, floor, mid, w + .13, .14, depth + .14)
      box(root, m.dark, 0, eave - .07, mid, w + .12, .15, depth + .12)
      const gableFront = random() < .5
      const gutter = roof(group(root, 0, 0, mid, gableFront ? 0 : Math.PI / 2), m,
        gableFront ? w : depth, gableFront ? depth : w, eave, .9 + random() * .74, pick(m.tile))
      for (const a of [-1, 1]) {
        const sideWall = group(root, a * w / 2, 0, mid, a * Math.PI / 2)
        windowBay(sideWall, m, random, 0, floor + 1.46, 0, 1.58, 1.03, random() < .27)
        const px = a * (w / 2 - .16)
        box(root, m.cedar, a * (w / 2 - .025), eave / 2, z, .096, eave, .105)
        cylinder(root, m.zinc, px, (gutter.y - .25) / 2, z + .152, .047, .047, gutter.y - .25, 8)
        rod(root, m.zinc, [px, gutter.y - .27, z + .152],
          [gableFront ? a * (w / 2 + gutter.run) : px, gutter.y, z + (gableFront ? .31 : gutter.run)], .049)
        for (const y of [.57, 2.68, 4.65]) box(root, m.steel, px, y, z + .089, .114, .035, .23)
      }
      const canopy = timber || i % 4 === 0
      if (canopy) {
        const awning = group(root, 0, 2.91, z)
        awning.rotateX(.275)
        tiledSlope(awning, m, m.tile[i % 3], w + .39, 1.19)
        for (const a of [-1, 1])
          rod(root, m.zinc, [a * (w / 2 - .16), 2.1, z + .152],
            [a * (w / 2 - .16), 2.435, z + 1.14], .039)
      }
      entrance(root, m, gateX, z, random() < .74, canopy)
      const lowerWidth = Math.min(w - 3.22, 2.91)
      windowBay(root, m, random, -sign * 1.05, 1.61, z, lowerWidth, 1.35, random() < .68)
      if (timber) {
        const frame = group(root, -sign * 1.05, 1.61, z + .206)
        for (let j = -11; j <= 11; j++) box(frame, m.cedar, j * lowerWidth / 22, 0, 0, .031, 1.47, .047)
        for (const dy of [-.72, -.21, .72]) box(frame, m.dark, 0, dy, -.054, lowerWidth + .16, .057, .162)
      }
      const balcony = random() < (timber ? .28 : .62)
      windowBay(root, m, random, -sign * 1.03, floor + (balcony ? 1.14 : 1.47), z,
        Math.min(w - 2.95, 3.11), balcony ? 1.93 : 1.23, random() < .52, balcony)
      windowBay(root, m, random, gateX, floor + 1.49, z, 1.26, 1.21, random() < .33)
      ac(root, m, acX, z, raised ? .22 : 0)
      frontage(root, m, width, gateX, lots.length, Math.floor(random() * 4))
      lots.push({ root, side, s, width, gateX, facadeZ: z, acX })
    }
  }
  return lots
}
