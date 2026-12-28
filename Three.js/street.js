import * as THREE from 'three'
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js'
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js'
import { ball, box, center, cylinder, glow, group, lot, mat, rng, rod, spill } from './kit.js'

const pi = Math.PI, half = pi / 2
const iron = mat(0x3f4543, .56, .55), zinc = mat(0x999f98, .48, .55)
const wire = mat(0x171b20, .68), enamel = mat(0xd1ceb7, .32)
const amber = mat(0xcf5214, .34), olive = mat(0x627269, .49, .31)
const globe = mat(0xffdfad, .32, 0, 0xffba64, 9)

function paint(w, h, draw) {
  const canvas = document.createElement('canvas')
  canvas.width = w
  canvas.height = h
  draw(canvas.getContext('2d'), w, h)
  const m = mat(0xffffff)
  m.map = new THREE.CanvasTexture(canvas)
  m.map.colorSpace = THREE.SRGBColorSpace
  m.map.anisotropy = 4
  return m
}

function plaque(parent, x, y, z, w, h, bg, fg, line, number) {
  const m = paint(256, 160, c => {
    c.fillStyle = bg
    c.fillRect(0, 0, 256, 160)
    c.strokeStyle = c.fillStyle = fg
    c.lineWidth = 3
    c.strokeRect(5, 5, 246, 150)
    c.textAlign = 'center'
    c.font = 'bold 34px sans-serif'
    c.fillText(line, 128, 50, 225)
    c.font = 'bold 82px sans-serif'
    c.fillText(number, 128, 132, 224)
  })
  box(parent, m, x, y, z, w, h, .012)
}

function streetlight(p, d, direct) {
  // Bent steel arm with a skirted enamel reflector and a frosted glass globe.
  const x = d * 1.08
  for (const y of [4.18, 4.5]) cylinder(p, zinc, 0, y, 0, .171, .171, .045, 16)
  rod(p, iron, [0, 4.18, 0], [d * .71, 4.66, 0], .024)
  rod(p, iron, [0, 4.5, 0], [d * .78, 4.68, 0], .042)
  rod(p, iron, [d * .77, 4.68, 0], [x, 4.68, 0], .042)
  cylinder(p, iron, x, 4.57, 0, .053, .08, .26)
  cylinder(p, olive, x, 4.43, 0, .105, .328, .16, 24)
  cylinder(p, iron, x, 4.35, 0, .33, .33, .033, 24)
  cylinder(p, enamel, x, 4.332, 0, .313, .306, .02, 24)
  ball(p, globe, x, 4.27, 0, .46, .275, .46)
  for (let i = 0; i < 5; i++) {
    const a = i * pi * .4
    rod(p, iron, [x, 4.105, 0], [x + .31 * Math.cos(a), 4.345, .31 * Math.sin(a)], .009)
  }
  cylinder(p, iron, x, 4.108, 0, .057, .045, .035)
  glow(p, x, 4.23, 0, 0xffaf52, 2.1, .38)
  spill(p, x, 4.01, 0, 0xffad58, 10, 7)
  if (direct) {
    const l = new THREE.PointLight(0xffb56b, 21, 9)
    l.position.set(x, 4, 0)
    p.add(l)
  }
}

function mirror(p, d) {
  rod(p, iron, [0, 3.1, 0], [d * .59, 3.1, 0], .042)
  const m = group(p, d * .56, 3.06, .08, d * .43)
  m.rotation.x = .14
  cylinder(m, amber, 0, 0, 0, .4, .36, .095, 32, half)
  const lens = new THREE.Mesh(new THREE.SphereGeometry(.372, 32, 20), mat(0xcbd6d8, .11, .95))
  lens.position.z = .033
  lens.scale.z = .21
  m.add(lens)
  const hood = new THREE.CylinderGeometry(.407, .405, .19, 32, 1, true, -1.12, 2.24)
  hood.rotateX(-half)
  hood.translate(0, 0, .065)
  const shade = new THREE.Mesh(hood, amber)
  m.add(shade)
  box(m, enamel, 0, -.688, 0, .17, .58, .033)
  const sign = paint(100, 320, c => {
    c.fillStyle = '#efeee5'
    c.fillRect(0, 0, 100, 320)
    c.fillStyle = '#df3618'
    c.font = 'bold 80px sans-serif'
    const chars = ['↑', '注', '意']
    chars.forEach((v, i) => c.fillText(v, 10, i * 97 + 85))
  })
  box(m, sign, 0, -.688, .021, .168, .57, .012)
}

function bicycles(scene) {
  const leather = mat(0x523326, .56), rust = mat(0x834929, .74, .23)
  const reflector = mat(0xbe2412, .26)
  const tyre = new THREE.TorusGeometry(.314, .022, 8, 44)
  const rim = new THREE.TorusGeometry(.291, .008, 6, 44)
  const guard = new THREE.TorusGeometry(.346, .014, 6, 28, pi * 1.09)
  const rear = -.547, front = .547, axle = .336
  for (const [s, side, color] of [[10.62, 1, 0x639b93], [22.4, -1, 0x8c3533]]) {
    const b = lot(scene, s, side, 2.328)
    const frame = mat(color, .43, .38)
    const bar = (a, to, r = .007, m = zinc) => rod(b, m, a, to, r, 6)
    function ring(geometry, m, x, angle = 0) {
      const mesh = new THREE.Mesh(geometry, m)
      mesh.position.set(x, axle, 0)
      mesh.rotation.z = angle
      b.add(mesh)
      return mesh
    }
    for (const x of [rear, front]) {
      ring(tyre, wire, x)
      ring(rim, zinc, x)
      ring(guard, frame, x, x < 0 ? -.087 : .47).scale.z = 1.87
      cylinder(b, zinc, x, axle, 0, .026, .026, .144, 10, half)
      for (let i = 0; i < 28; i++) {
        const a = i * pi / 14, off = i % 2 ? 1 : -1
        const at = (t, r, z) => [x + r * Math.cos(t), axle + r * Math.sin(t), z]
        bar(at(a + off * .8, .024, .042 * off), at(a, .292, 0), .0019)
      }
      box(b, amber, x - .19, .428, 0, .062, .018, .012, 0, 0, -.43)
    }
    // Step-through frame, chainguard, saddle and seatpost.
    bar([-.078, .289, 0], [-.213, .826, 0], .019, frame)
    bar([-.185, .735, 0], [-.216, .846, 0], .014)
    bar([-.081, .294, 0], [.136, .377, 0], .024, frame)
    bar([.12, .368, 0], [.426, .774, 0], .023, frame)
    bar([-.112, .414, 0], [.216, .499, 0], .014, frame)
    bar([.454, .675, 0], [.394, .896, 0], .026, frame)
    bar([.454, .697, -.05], [.454, .697, .05], .018, frame)
    bar([.402, .859, 0], [.399, .87, 0], .027, rust)
    bar([.394, .896, 0], [.362, 1.013, 0], .015)
    const brake = new THREE.QuadraticBezierCurve3(new THREE.Vector3(.349, 1.058, .175),
      new THREE.Vector3(.188, .775, .178), new THREE.Vector3(.454, .697, .046))
    b.add(new THREE.Mesh(new THREE.TubeGeometry(brake, 9, .004, 4), wire))
    ball(b, leather, -.241, .866, 0, .211, .08, .19)
    ball(b, leather, -.147, .863, 0, .167, .057, .093)
    bar([-.078, .289, -.104], [-.078, .289, .104], .017, iron)
    cylinder(b, frame, -.078, .289, .062, .101, .101, .049, 24, half)
    box(b, frame, -.314, .313, .062, .48, .079, .042, 0, 0, -.11)
    cylinder(b, rust, -.078, .289, .091, .027, .027, .015, 10, half)
    for (const d of [-1, 1]) {
      const z = d * .057
      const hub = [rear, axle, z]
      bar(hub, [-.078, .289, z], .012, frame)
      bar(hub, [-.178, .692, z * .72], .012, frame)
      bar(hub, [-.681, .736, z], .006)
      bar(hub, [-.414, .736, z], .006)
      bar([-.731, .736, z], [-.178, .692, z], .009)
      bar(hub, [-.637, .011, d * .112], .011, iron)
      bar([front, axle, z], [.455, .697, z * .85], .015, frame)
      bar([front, axle, z], [.664, .731, z], .006)
      bar([-.078, .289, d * .1], [-.078 + d * .065, .289 + d * .139, d * .1], .013)
      box(b, wire, -.078 + d * .065, .289 + d * .139, .14 * d, .083, .025, .089)
      box(b, amber, -.034 + d * .065, .289 + d * .139, .14 * d, .007, .013, .067)
      bar([.362, 1.013, 0], [.357, 1.066, .163 * d], .012)
      bar([.357, 1.066, .163 * d], [.198, 1.071, .254 * d], .013)
      bar([.306, 1.068, .193 * d], [.198, 1.071, .254 * d], .02, leather)
      bar([.349, 1.058, .175 * d], [.269, 1.024, .28 * d], .007, iron)
    }
    bar([-.637, .011, .112], [-.637, .011, -.112], .011, iron)
    for (let i = 0; i < 5; i++) {
      const x = -.72 + i * .126, y = .736 - i * .01
      bar([x, y, -.065], [x, y, .065], .006, i === 2 ? rust : zinc)
    }
    box(b, reflector, -.739, .715, 0, .019, .059, .084)
    cylinder(b, zinc, .724, .656, 0, .035, .044, .087, 10, 0, 0, half)
    cylinder(b, enamel, .772, .656, 0, .031, .031, .009, 10, 0, 0, half)
    bar([.724, .656, 0], [.691, .73, 0], .009)
    // Tapered wire basket, attached to the fork crown and both front dropouts.
    box(b, iron, .624, .732, 0, .242, .01, .297)
    bar([.448, .741, 0], [.55, .736, 0], .01)
    for (const d of [-1, 1]) {
      const edge = (k, t, lateral) => [.624 + k * (.121 + t * .041), .733 + .236 * t, lateral * (.147 + t * .044)]
      for (let i = 0; i <= 10; i++) {
        const u = i / 5 - 1
        bar(edge(d, 0, u), edge(d, 1, u), .0028, iron)
        if (i && i < 10) bar(edge(u, 0, d), edge(u, 1, d), .0028, iron)
      }
      for (let i = 0; i <= 5; i++) {
        const t = i / 5, r = i === 5 ? .006 : .0029
        bar(edge(d, t, -1), edge(d, t, 1), r, i === 5 ? zinc : iron)
        bar(edge(-1, t, d), edge(1, t, d), r, i === 5 ? zinc : iron)
      }
    }
  }
}

function kei(scene) {
  const s = 33, x = center(s) + .94
  const car = group(scene, x, 0, -s, Math.atan((center(s - 2) - center(s + 2)) / 4))
  const pearl = mat(0xd3d8ce, .25, .29), glass = mat(0x344957, .11, .36)
  Object.assign(glass,{transparent:true,opacity:.61,side:THREE.DoubleSide,depthWrite:false})
  const chrome = mat(0xd4dbdb, .19, .78), rubber = mat(0x151619, .81)
  const red = mat(0x9f130c, .23, .21, 0xf42918, .69)
  const lamp = mat(0xfff5db, .18, 0, 0xffedcd, 15)
  const shade = paint(256, 512, c => {
    c.filter = 'blur(15px)'
    c.fillRect(58, 95, 140, 322)
  })
  const shadow = new THREE.Mesh(new THREE.PlaneGeometry(2.56, 5.12),
    new THREE.MeshBasicMaterial({ map: shade.map, transparent: true, opacity: .74, depthWrite: false }))
  shadow.rotation.x = -half
  shadow.position.y = .004
  car.add(shadow)
  function rounded(m, x, y, z, w, h, l, r) {
    const part = new THREE.Mesh(new RoundedBoxGeometry(w, h, l, 2, r), m)
    part.position.set(x, y, z)
    car.add(part)
    return part
  }
  // Extrude the side profile across the wheel track, leaving open wheel arches.
  function shell(m, profile, width, radius) {
    const g = new THREE.ExtrudeGeometry(profile, {
      depth: width - 2 * radius, bevelThickness: radius, bevelSize: radius,
      bevelSegments: 3, curveSegments: 8
    })
    g.translate(0, 0, radius - width / 2)
    g.rotateY(half)
    car.add(new THREE.Mesh(g, m))
  }
  const side = new THREE.Shape()
  side.moveTo(-1.59, .269)
  for (const z of [-1.075, 1.075]) {
    side.lineTo(z - .359, .289)
    side.absarc(z, .289, .359, pi, 0, true)
  }
  side.lineTo(1.59, .269)
  side.lineTo(1.59, .888)
  side.lineTo(-.986, .888)
  side.lineTo(-1.59, .798)
  side.closePath()
  shell(pearl, side, 1.46, .048)
  rounded(rubber, 0, .29, 0, 1.11, .254, 3.11, .04)
  const cab = new THREE.Shape()
  cab.moveTo(-.975, .953)
  cab.lineTo(-.592, 1.54)
  cab.lineTo(1.493, 1.54)
  cab.lineTo(1.545, .953)
  cab.closePath()
  shell(glass, cab, 1.381, .047)
  // Dark seats, right-hand drive, dashboard and rear-view mirror behind tinted glass.
  const fabric = mat(0x2e2b29)
  box(car,wire,0,.917,-.29,1.355,.06,2.42)
  box(car,wire,0,.97,.726,1.331,.092,.35)
  box(car,wire,0,1.54,.524,.023,.118,.024)
  rounded(wire,0,1.465,.53,.243,.076,.049,.021)
  for (const u of [-.34,.34]) {
    rounded(fabric,u,1.063,-.175,.55,.412,.14,.066)
    rounded(fabric,u,1.353,-.206,.246,.189,.151,.063)
    for (const dx of [-.062,.062]) cylinder(car,chrome,u+dx,1.284,-.206,.009,.009,.12)
    box(car,wire,u,1.512,.51,.49,.04,.17)
  }
  const steering = new THREE.Mesh(new THREE.TorusGeometry(.166,.017,8,36),wire)
  steering.position.set(-.344,1.018,.438)
  steering.rotation.x=.46
  car.add(steering)
  rod(car,wire,[-.344,1.018,.438],[-.344,.929,.679],.052)
  box(car,wire,-.344,1.018,.438,.32,.059,.045)
  rounded(pearl, 0, 1.617, -.45, 1.424, .121, 2.226, .059)
  rounded(pearl, 0, .351, 1.612, 1.47, .252, .159, .067)
  rounded(pearl, 0, .361, -1.609, 1.47, .253, .159, .066)
  rounded(rubber, 0, .637, 1.641, .895, .371, .09, .044)
  rounded(wire, 0, .332, 1.683, .886, .136, .032, .015)
  for (let i = 0; i < 6; i++) box(car, i === 4 ? chrome : iron, 0, .5 + .056 * i, 1.69, .844, .013, .016)
  plaque(car, 0, .398, 1.71, .33, .165, '#ffc73b', '#222823', '練馬 580', 'か 12-08')
  plaque(car, 0, .61, -1.65, .33, .165, '#ffc73b', '#222823', '練馬 580', 'か 12-08')
  box(car, chrome, 0, .84, 1.639, 1.35, .027, .025)
  rod(car, iron, [-.591, .848, 1.576], [.591, .848, 1.576], .005)
  box(car, red, 0, 1.542, -1.552, .39, .04, .021)
  box(car, iron, 0, .92, -1.64, 1.15, .026, .019)
  box(car, chrome, 0, .756, -1.645, .348, .047, .029)
  rod(car, iron, [.04, .955, -1.611], [.534, 1.01, -1.599], .012)
  rod(car, wire, [0, 1.664, -1.318], [0, 1.895, -1.517], .01)
  const arch = new THREE.TorusGeometry(.323, .014, 6, 20, pi)
  for (const d of [-1, 1]) {
    for (const z of [-1.075, 1.075]) {
      const trim = new THREE.Mesh(arch, iron)
      trim.rotation.y = half
      trim.position.set(.72 * d, .289, z)
      car.add(trim)
      cylinder(car, rubber, d * .637, .278, z, .278, .278, .198, 32, 0, 0, half)
      cylinder(car, chrome, d * .741, .278, z, .181, .181, .014, 24, 0, 0, half)
      cylinder(car, iron, d * .753, .278, z, .162, .162, .015, 24, 0, 0, half)
      for (let i = 0; i < 8; i++) {
        const a = i * pi / 4
        rod(car, chrome, [d * .765, .278, z], [d * .765, .278 + .16 * Math.cos(a), z + .16 * Math.sin(a)], .017)
      }
      cylinder(car, chrome, d * .769, .278, z, .067, .067, .02, 12, 0, 0, half)
    }
    const pivot = d * .309
    rod(car, iron, [.622 * d, .933, 1.003], [.591 * d, .848, 1.576], .005)
    rod(car, zinc, [pivot - .239, .944, 1.048], [pivot, 1.05, .988], .009)
    rod(car, wire, [pivot - .24, 1.019, 1.009], [pivot + .24, 1.081, .967], .014)
    rod(car, pearl, [.678 * d, .925, 1.007], [.667 * d, 1.592, .587], .038)
    rod(car, pearl, [.673 * d, .925, -1.548], [.657 * d, 1.59, -1.501], .057)
    for (const z of [-1.005, -.062]) {
      box(car, wire, .693 * d, 1.252, z, .036, .654, .107)
      box(car, iron, .731 * d, .598, z + .018, .004, .637, .009)
    }
    for (const z of [.083, -.191]) rounded(chrome, .742 * d, .82, z, .046, .034, .133, .015)
    box(car, chrome, .729 * d, .883, -.29, .009, .017, 2.47)
    box(car, rubber, .715 * d, .239, 0, .041, .059, 1.45)
    rod(car, iron, [.67 * d, .951, .84], [.806 * d, 1.028, .81], .031)
    rounded(pearl, .826 * d, 1.049, .805, .178, .104, .133, .05)
    rounded(iron, .826 * d, 1.049, .749, .166, .083, .042, .02)
    const u = .548 * d
    rounded(iron, u, .713, 1.641, .326, .198, .079, .033)
    rounded(lamp, u, .713, 1.678, .259, .12, .049, .024)
    rounded(amber, .681 * d, .712, 1.677, .039, .093, .033, .016)
    rounded(iron, u, .368, 1.687, .182, .121, .025, .012)
    cylinder(car, chrome, u, .37, 1.702, .043, .043, .017, 16, half)
    rounded(red, .622 * d, .931, -1.62, .142, .849, .077, .037)
    rounded(enamel, .623 * d, .785, -1.659, .121, .084, .023, .011)
    glow(car, u, .713, 1.767, 0xffebc7, 1.49, .78)
    spill(car, u, .6, 2.15, 0xffddb2, 6, 3.8)
    const beam = new THREE.SpotLight(0xffe5bd, 39, 15, .44, .84)
    beam.position.set(u, .708, 1.751)
    beam.target.position.set(u * 1.45, -.12, 7)
    car.add(beam, beam.target)
  }
  return car
}

export function street(scene, lots) {
  const poles = [], cables = [], random = rng(718)
  const cement = paint(128, 1024, (c, w, h) => {
    const pixels = c.createImageData(w, h)
    const streaks = Array.from({length: w}, () => random() * 14)
    for (let i = 0; i < w * h; i++) {
      const v = 119 + streaks[i % w] + random() * 47 - 78 * Math.pow(i / (w * h), 23)
      pixels.data.set([v, v - 2, v - 6, 255], i * 4)
    }
    c.putImageData(pixels, 0, 0)
  })
  const stripes = paint(256, 256, c => {
    c.fillStyle = '#262625'
    c.fillRect(0, 0, 256, 256)
    c.strokeStyle = '#e6ad31'
    c.lineWidth = 25
    for (let y = 0; y <= 512; y += 64) {
      c.beginPath()
      c.moveTo(0, y)
      c.lineTo(256, y - 256)
      c.stroke()
    }
  })
  function sag(a, b, dip, radius = .015) {
    const middle = a.clone().lerp(b, .5)
    middle.y -= 2 * dip
    const path = new THREE.QuadraticBezierCurve3(a, middle, b)
    cables.push(new THREE.TubeGeometry(path, Math.min(16, 5 + Math.floor(a.distanceTo(b))), radius, 4))
  }
  const at = (p, x, y, z = 0) => new THREE.Vector3(x, y, z).add(p.position)
  for (const side of [-1, 1]) {
    const main = side < 0, d = -side, h = main ? 10.85 : 8.85
    let prev
    for (const s of main ? [-11, 7, 26, 43, 64] : [-3, 21, 39, 57]) {
      const pole = group(scene, center(s) + side * 2.16, 0, -s)
      poles.push(pole)
      cylinder(pole, cement, 0, h / 2, 0, .093, .184, h, 20)
      cylinder(pole, iron, 0, .12, 0, .203, .218, .24, 16)
      cylinder(pole, stripes, 0, .704, 0, .18, .189, .873, 20)
      for (const y of [.274, 1.131, 1.647, 1.912, 5.58, 6.16, 6.73, h - .59]) {
        const r = .194 - .09 * y / h
        cylinder(pole, iron, 0, y, 0, r, r, .039, 16)
      }
      for (let y = 2.53, sign = 1; y < h - .7; y += .45, sign *= -1) {
        rod(pole, zinc, [0, y, 0], [.175 * d, y, sign * .19], .016)
      }
      const label = group(pole, 0, 0, 0, d * .731)
      plaque(label, 0, 1.782, .184, .234, .17, '#136567', '#fdfae2', '緑ヶ丘二丁目', String(6 + poles.length))
      box(pole, olive, .197 * d, 5.856, 0, .206, .573, .275)
      const runs = []
      for (const y of [h - .61, 6.58, 5.69]) {
        const top = y > 7
        box(pole, iron, d * .16, y, .093, top ? 1.69 : .952, .076, .097)
        for (const x of top ? [-.507, .227, .867] : [-.217, .531]) {
          rod(pole, zinc, [0, y - .428, .093], [x * d, y, .093], .019)
          cylinder(pole, iron, d * x, y + .144, .093, .024, .024, .241, 6)
          for (let j = 0; j < 3; j++) {
            cylinder(pole, enamel, d * x, y + .128 + .049 * j, .093, .048, .071, .044, 8)
          }
          runs.push([x * d, y + .261, top ? .49 : .79, top ? .016 : .022])
        }
      }
      runs.push([d * .18, 6.302, .7, .023], [d * .524, 5.836, .819, .014])
      if (prev) {
        for (const [x, y, dip, radius] of runs) {
          sag(at(prev, x, y, .093), at(pole, x, y, .093), dip + .13 * random(), radius)
        }
      }
      prev = pole
      if (main && s !== 64) {
        box(pole, iron, .199, 7.802, 0, .539, .127, .735)
        rod(pole, iron, [0, 7.203, 0], [.419, 7.792, 0], .041)
        cylinder(pole, olive, .427, 8.269, 0, .29, .286, .836, 16)
        for (const y of [7.877, 8.012, 8.532, 8.692]) cylinder(pole, zinc, .427, y, 0, .314, .314, .038, 16)
        for (const z of [-.167, .167]) {
          cylinder(pole, enamel, .425, 8.818, z, .063, .089, .23)
          sag(at(pole, .425, 8.923, z), at(pole, z > 0 ? .867 : .227, 10.501, .093), -.189)
          sag(at(pole, .596, 8.492, z), at(pole, .531, 6.841, .093), .485)
        }
      }
      if ([-3, 7, 21, 43, 57].includes(s)) streetlight(pole, d, s !== 57)
      if (s === 21) mirror(pole, d)
    }
  }
  // Cross the carriageway at individual spans. Long service drops hang lower.
  for (let i = 0; i < 4; i++) {
    for (const y of [5.956, 6.841]) {
      sag(at(poles[i + 1], .531, y, .093), at(poles[i + 5], -.531, y, .093), .514)
    }
    if (i < 3) {
      const left = poles[i + 1], right = poles[i + 6]
      sag(at(left, .531, 6.841, .093), at(right, -.531, 5.951, .093), .928, .019)
      sag(at(left, .188, 6.302), at(right, -.531, 5.836, .093), .883, .012)
    }
  }
  for (const { root, s, side, width, facadeZ } of lots) {
    const near = poles.filter(p => Math.sign(p.position.x - center(-p.position.z)) === side)
    const pole = near.reduce((a, b) => Math.abs(a.position.z + s) < Math.abs(b.position.z + s) ? a : b)
    const x = width * .329
    box(root, iron, x, 4.427, facadeZ + .20, .093, .087, .4)
    cylinder(root, enamel, x, 4.515, facadeZ + .358, .051, .051, .131)
    const end = root.localToWorld(new THREE.Vector3(x, 4.579, facadeZ + .358))
    sag(at(pole, side * .217, 5.951, .093), end, .232 + .187 * random(), .012)
  }
  scene.add(new THREE.Mesh(mergeGeometries(cables), wire))
  bicycles(scene)
  return { car: kei(scene), poles }
}
