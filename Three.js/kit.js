import * as THREE from 'three'

export function rng(seed) {
  return () => ((seed = Math.imul(1664525, seed) + 1013904223 >>> 0) / 4294967296)
}

export const center = s => .055 * s - .85 * Math.sin(s * .137) + .15 * Math.sin(.31 * s)
export const heading = s => -Math.atan(center(s + .5) - center(s - .5))

export function group(parent, x = 0, y = 0, z = 0, ry = 0) {
  const g = new THREE.Group()
  g.position.set(x, y, z)
  g.rotation.y = ry
  parent.add(g)
  return g
}

export function lot(parent, s, side, offset) {
  return group(parent, center(s) + side * offset, 0, -s, heading(s) - side * Math.PI / 2)
}

export function mat(color, roughness = .85, metalness = 0, emissive = 0, emissiveIntensity = 1) {
  return new THREE.MeshStandardMaterial({color, roughness, metalness, emissive, emissiveIntensity})
}

const cube = new THREE.BoxGeometry()
const sphere = new THREE.SphereGeometry(.5, 10, 7)
const tubes = new Map()
const up = new THREE.Vector3(0, 1, 0)

function mesh(parent, geometry, material, x, y, z, w, h, d, rx = 0, ry = 0, rz = 0) {
  const obj = new THREE.Mesh(geometry, material)
  obj.position.set(x, y, z)
  obj.scale.set(w, h, d)
  obj.rotation.set(rx, ry, rz)
  parent.add(obj)
  return obj
}

export function box(parent, material, ...args) {
  return mesh(parent, cube, material, ...args)
}
export function ball(parent, material, ...args) {
  return mesh(parent, sphere, material, ...args)
}
export function cylinder(parent, material, x, y, z, rt, rb, h, segments = 10, ...rotation) {
  const r = Math.max(rt, rb) || 1
  const key = [rt/r, rb/r, segments].join()
  if (!tubes.has(key)) tubes.set(key, new THREE.CylinderGeometry(rt/r, rb/r, 1, segments))
  return mesh(parent, tubes.get(key), material, x, y, z, r, h, r, ...rotation)
}
export function rod(parent, material, a, b, r, segments = 7, rEnd = r) {
  const start = new THREE.Vector3(...a)
  const dir = new THREE.Vector3(...b).sub(start)
  const mid = start.addScaledVector(dir, .5)
  const obj = cylinder(parent, material, mid.x, mid.y, mid.z, rEnd, r, dir.length(), segments)
  obj.quaternion.setFromUnitVectors(up, dir.normalize())
  return obj
}

let halo
export function glow(parent, x, y, z, color, diameter, opacity) {
  if (!halo) {
    const canvas = document.createElement('canvas')
    canvas.width = canvas.height = 128
    const ctx = canvas.getContext('2d')
    const gradient = ctx.createRadialGradient(64,64,0,64,64,64)
    for (const [t,a] of [[0,1],[.06,.65],[.16,.28],[.4,.085],[.7,.015],[1,0]]) {
      gradient.addColorStop(t, 'rgba(255,255,255,' + a + ')')
    }
    ctx.fillStyle = gradient
    ctx.fillRect(0,0,128,128)
    halo = new THREE.CanvasTexture(canvas)
  }
  const sprite = new THREE.Sprite(new THREE.SpriteMaterial({
    color, map: halo, opacity, transparent: true, blending: THREE.AdditiveBlending, depthWrite: false, fog: false
  }))
  sprite.position.set(x,y,z)
  sprite.scale.set(diameter,diameter,1)
  parent.add(sprite)
  return sprite
}

export const lights = []
export function spill(parent, x, y, z, color, intensity, range) {
  const position = parent.localToWorld(new THREE.Vector3(x,y,z))
  lights.push({position, color: new THREE.Color(color).multiplyScalar(intensity), range})
}

// Static geometry only. Keep groups for camera collision coordinates.
export function batch(scene) {
  scene.updateMatrixWorld(true)
  const batches = new Map()
  scene.traverse(obj => {
    if (!obj.isMesh || obj.isInstancedMesh || Array.isArray(obj.material)) return
    obj.castShadow = !obj.material.transparent && !obj.material.emissive?.getHex()
    obj.receiveShadow = true
    const key = obj.material.id + '/' + obj.geometry.id
    if (!batches.has(key)) batches.set(key, [])
    batches.get(key).push(obj)
  })
  for (const objects of batches.values()) {
    if (objects.length < 2) continue
    const first = objects[0]
    const instances = new THREE.InstancedMesh(first.geometry, first.material, objects.length)
    instances.castShadow = first.castShadow
    instances.receiveShadow = true
    for (let i=0; i<objects.length; i++) {
      instances.setMatrixAt(i, objects[i].matrixWorld)
      objects[i].removeFromParent()
    }
    scene.add(instances)
  }
}
