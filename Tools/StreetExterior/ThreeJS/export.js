import * as T from 'three'
import { GLTFExporter } from 'three/addons/exporters/GLTFExporter.js'
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js'
import { houses } from './houses.js'
import { street, streetlight, mirror } from './street.js'
import { gardens } from './gardens.js'
import { road } from './road.js'

const materials = new Map()
const maps = new Map()
const names = new Map()
const exporter = new GLTFExporter()
exporter.register(writer => ({
  writeTexture(map, texture) {
    writer.json.images[texture.source].name = texture.name
  },
  writeMesh(object, mesh) {
    mesh.name = object.name
  }
}))

async function save(name, binary) {
  const bytes = new Uint8Array(binary)
  let text = ''
  for (let i=0; i<bytes.length; i+=32768) text += String.fromCharCode(...bytes.subarray(i, i+32768))
  await saveFile(name, btoa(text))
}

function texture(map, name) {
  if (!map || maps.has(map)) return
  map.flipY = false
  if (names.has(name)) {
    map.name = name
    return
  }
  names.set(name, map)
  maps.set(map, name)
  map.name = name
}

function material(m) {
  if (m.name) return materials.get(m.name)
  const hex = m.color.getHexString()
  if (m.map && !m.map.name) throw Error('Unnamed texture for ' + hex)
  const prefix = m.map?.name || (m.emissive?.getHex() ? 'Glow' : 'Paint')
  m.name = prefix + 'C' + hex + 'R' + Math.round((m.roughness ?? 1)*100)
    + 'M' + Math.round((m.metalness ?? 0)*100)
  if (m.emissive?.getHex()) m.name += 'E' + m.emissive.getHexString() + 'I' + Math.round(m.emissiveIntensity*1000)
  // KHR_materials_emissive_strength is optional. Keep dim window factors in core glTF.
  if (m.emissiveIntensity < 1) {
    m.emissive.multiplyScalar(m.emissiveIntensity)
    m.emissiveIntensity = 1
  }
  // Height in the web version comes from base color. Keep the source PNG for
  // reuse but don't require the experimental glTF bump extension at import.
  if (m.map?.name === 'DrainGrit') m.map.repeat.set(1,1)
  m.bumpMap = null
  m.bumpScale = 1
  if (!materials.has(m.name)) materials.set(m.name, m)
  return materials.get(m.name)
}

function geometry(object) {
  const g = object.geometry.clone()
  if (!g.index) {
    const count = g.attributes.position.count
    g.setIndex(Array.from({length:count}, (_, i) => i))
  }
  g.clearGroups()
  // glTF and DCC tools use V=0 at the top. Embed the same upright pixels
  // as the standalone PNG instead of letting GLTFExporter flip the image.
  const uv = g.attributes.uv
  for (let i=0; i<uv.count; i++) {
    if (object.material.map?.name === 'DrainGrit') uv.setXY(i, uv.getX(i)*1.6, 1-uv.getY(i)*3.2)
    else uv.setY(i, 1-uv.getY(i))
  }
  return g.applyMatrix4(object.matrixWorld)
}

// Flatten local transforms while preserving named part roots. One draw per
// distinct material per independently removable part, including repeated tiles.
async function model(name, parts, offset=null, yaw=0) {
  const root = new T.Group()
  root.name = name
  for (const [part, items] of Object.entries(parts)) {
    const byMaterial = new Map()
    for (const obj of items) {
      obj.updateWorldMatrix(true, true)
      obj.traverse(child => {
        if (!child.isMesh) return
        const m = material(child.material)
        if (!byMaterial.has(m.name)) byMaterial.set(m.name, {m, geos:[]})
        byMaterial.get(m.name).geos.push(geometry(child))
      })
    }
    if (!byMaterial.size) throw Error('Empty mesh ' + name + '/' + part)
    const group = new T.Group()
    group.name = part
    for (const {m, geos} of byMaterial.values()) {
      const g = mergeGeometries(geos)
      if (!g) throw Error('Cannot merge ' + part)
      if (yaw) g.rotateY(yaw)
      if (m.normalMap) g.computeTangents()
      const mesh = new T.Mesh(g, m)
      mesh.name = part + '_' + m.name
      group.add(mesh)
    }
    root.add(group)
  }
  const bounds = new T.Box3().setFromObject(root)
  const pivot = bounds.getCenter(new T.Vector3())
  pivot.y = bounds.min.y
  const delta = offset || pivot.multiplyScalar(-1).toArray()
  root.traverse(obj => { if (obj.isMesh) obj.geometry.translate(...delta) })
  const size = bounds.getSize(new T.Vector3())
  console.log(name, size.toArray().map(x => x.toFixed(3)).join(' x '))
  const bytes = await exporter.parseAsync(root, { binary:true, onlyVisible:false })
  await save(name + '.glb', bytes)
}

function splitHouse(root) {
  const parts = {}
  const marks = root.userData.marks
  for (let i=0; i<marks.length; i++) {
    const [start, part] = marks[i]
    const children = root.children.slice(start, marks[i+1]?.[0])
    if (children.length) (parts[part] ??= []).push(...children)
  }
  return parts
}

function unwrap(obj) {
  obj.removeFromParent()
  obj.position.set(0,0,0)
  obj.rotation.set(0,0,0)
  return obj
}

async function residences() {
  const lots = houses(new T.Scene())
  const m = globalThis.surfaces
  for (const [key, map] of Object.entries({
    Plaster:m.render[0].map, Siding:m.wood[0].map, BlockWall:m.blocks.map,
    CedarFence:m.fence.map, Enamel:m.cap.map, ACGrille:m.vent.map, Shoji:m.shoji.map
  })) texture(map,key)
  m.panes.forEach((m,i) => texture(m.map, 'Curtain' + (i+1)))
  const groups = lots.map(({root}, i) => {
    const parts = splitHouse(unwrap(root))
    texture(parts.Plaque.at(-1).material.map, 'Address' + (i+1))
    if (parts.NoticeBoard) texture(parts.NoticeBoard[0].children.at(-1).material.map, 'Notices')
    return parts
  })
  // Web rear boundary spans adjacent lots. Trim its overlap for snapping
  // standalone houses to the declared widths.
  for (const [id, i] of Object.entries({HouseA:2, HouseB:3, HouseC:14, HouseD:16})) {
    const parts = groups[i]
    const {width, gateX} = lots[i]
    parts.Ground[0].scale.x = parts.Boundary[0].scale.x = width
    parts.Boundary[1].position.x = (-width + parts.Boundary[1].scale.x) / 2
    console.log(id, 'frontage', width, 'gate X glTF', gateX)
    await model(id, parts, [0,0,5])
  }
  const first = groups[2]
  const gated = groups.find(g => g.Gate)
  const siding = groups.find(g => g.LowerWall[0].material.map === m.wood[0].map)
  const window = groups.find(g => g.Window[0].children[1].material === m.shoji)
  const balcony = groups.find(g => g.Balcony[0].children.length > 20)
  for (const part of ['Roof','Door','Gutters','Plaque','NoticeBoard','Mailbox'])
    await model(part, {[part]:first[part]})
  await model('AC', {Compressor:groups.find(g => !g.AC[0].position.y).AC})
  await model('Window', {Frame:window.Window})
  await model('Balcony', {BalconyWindow:balcony.Balcony})
  await model('Fence', {FencePanels:first.Fence})
  await model('Gate', {Gate:gated.Gate, Posts:gated.Gateposts, Plaque:gated.Plaque, Mailbox:gated.Mailbox})
  // Thin reusable cladding sections, retaining the source module UVs.
  for (const [id, surface] of [['Siding', siding.LowerWall[0]], ['Wall',first.UpperWall[0]]]) {
    const panel = surface.clone()
    panel.scale.z = .16
    await model(id, {Panel:[panel]})
  }
  return lots
}

async function utilities() {
  const scene = new T.Scene()
  const {car, poles} = street(scene, [])
  const wires = scene.children.find(item => item.isMesh)
  const bikes = scene.children.filter(item => item.isGroup && item !== car && !poles.includes(item))
  scene.traverse(o => {
    const map = o.material?.map
    if (!map) return
    const {width, height} = map.image
    const name = o.isSprite ? 'Halo' : height === 1024 ? 'PoleConcrete' :
      height === 320 ? 'Caution' : height === 256 ? 'WarningStripes' :
      height === 512 ? 'CarShadow' : o.parent === car ? 'CarPlate' :
      'PoleAddress' + (poles.indexOf(o.parent.parent)+1)
    texture(map, name)
  })
  const {cables} = globalThis
  const tower = poles[0]
  const from = tower.position, to = poles[1].position
  const zMid = (from.z+to.z)/2+.093
  const span = [], transformer = []
  for (const g of cables) {
    const {v0, v2} = g.parameters.path
    if (v0.z === from.z+.093 && v2.z === to.z+.093) {
      const geo = g.clone()
      const p = geo.attributes.position, uv = geo.attributes.uv
      for (let i=0; i<p.count; i++)
        p.setXYZ(i, p.getX(i)-T.MathUtils.lerp(from.x,to.x,uv.getX(i)), p.getY(i), p.getZ(i)-zMid)
      span.push(new T.Mesh(geo,wires.material))
    } else if (Math.abs(v0.z-from.z)<.2 && Math.abs(v2.z-from.z)<.2)
      transformer.push(new T.Mesh(g.clone().translate(-from.x,0,-from.z), wires.material))
  }
  if (span.length !== 9 || transformer.length !== 4) throw Error('Unexpected cable layout')
  const origin = [0,0,0]
  await model('WireSpan', {ServiceLines:span}, origin)
  await model('Pole', {Tower:[unwrap(tower)], TransformerCables:transformer}, origin)
  const drop = new T.QuadraticBezierCurve3(new T.Vector3(), new T.Vector3(0,-1.31,2.5), new T.Vector3(0,-1.372,5))
  await model('ServiceDrop', {Drop:[new T.Mesh(new T.TubeGeometry(drop,10,.012,4),wires.material)]}, origin)
  const lamp = new T.Group(), sign = new T.Group()
  streetlight(lamp,1,false)
  mirror(sign,1)
  texture(sign.children[1].children.at(-1).material.map, 'Caution')
  await model('Streetlight', {Arm:[lamp]}, origin, -Math.PI/2)
  await model('Mirror', {TrafficMirror:[sign]})
  await model('Bike', {Bicycle:[unwrap(bikes[0])]}, origin, -Math.PI/2)
  unwrap(car)
  const body = car.children.filter(o => o.isMesh && !o.material.isMeshBasicMaterial)
  const lights = body.filter(o => o.material.emissiveIntensity > 1)
  await model('Car', {Body:body.filter(o => !lights.includes(o)), Headlights:lights}, origin)
}

async function plants(lots) {
  const gardensOnly = lots.map(lot => ({...lot, root:new T.Group()}))
  gardens(new T.Scene(), gardensOnly)
  const trees = {}, pots = {}
  let shrub
  for (const {side,root} of gardensOnly) {
    for (const item of root.children.filter(c => c.isGroup)) {
      const tree = item.position.z === -.6
      const pine = tree && side < 0
      if (tree) trees[pine ? 'Pine' : 'Broadleaf'] ??= item
      else if (item.position.z === -.68) shrub ??= item
      else if (item.children[0].geometry.type === 'BoxGeometry') pots.Planter ??= item
      else if (item.children.at(-1).children.length === 20) pots.Pot ??= item
      else pots.FlowerPot ??= item
    }
  }
  // A planter alternates blossoms and plain leaves. Both have identical sizes.
  for (const [name,tree] of Object.entries(trees))
    tree.traverse(obj => {
      const map = obj.material?.map
      if (map) texture(map, map.image.width === 128 ? 'Bark' : name)
    })
  pots.Planter.traverse(obj => texture(obj.material?.map, 'Blossoms'))
  if (names.get('Broadleaf') === undefined || !shrub || Object.keys(trees).length !== 2) throw Error('Missing plants')
  for (const [name, item] of Object.entries({...trees,...pots,Shrub:shrub})) {
    unwrap(item)
    item.scale.setScalar(1)
    await model(name,{Plant:[item]},[0,0,0])
  }
}

// Run road.js's own material equations on a flat UV tile. Reflection,
// camera-distance attenuation and time belong to the consuming renderer.
function bakeAsphalt(surface) {
  const shader = { uniforms:{}, vertexShader:'', fragmentShader:'#include <map_fragment>' }
  surface.material.onBeforeCompile(shader)
  const {fissures, grit} = shader.uniforms
  texture(fissures.value,'AsphaltCracks')
  texture(grit.value,'AsphaltNoise')
  const source = shader.fragmentShader
  const code = source.slice(source.indexOf('float noise2'), source.indexOf('float ripple'))
  const equations = source.slice(source.indexOf('vec2 p=street'))
  if (!code || !equations.includes('float gloss=')) throw Error('Unexpected road shader')
  const renderer = new T.WebGLRenderer({preserveDrawingBuffer:true})
  renderer.setSize(768,2048)
  const camera = new T.Camera()
  const shaderMat = new T.ShaderMaterial({
    uniforms:{fissures, grit, channel:{value:0}, base:{value:surface.material.color}},
    vertexShader:'varying vec2 coord; void main(){ coord = uv; gl_Position = vec4(position.xy,0.,1.); }',
    fragmentShader:`
      uniform sampler2D grit, fissures;
      uniform int channel;
      uniform vec3 base;
      varying vec2 coord;
      ${code}
      vec3 sampleRoad(vec3 street) {
        vec4 diffuseColor=vec4(base,1.);
        ${equations}
        vec2 slope=((sand.xy-.5)*.54+(gravel.xy-.5)*.40)*mix(1.,.012,pool);
        if(channel==0) return sRGBTransferOETF(diffuseColor).rgb;
        if(channel==1) return vec3(1.,gloss,0.);
        if(channel==2) return vec3(gloss);
        return normalize(vec3(slope,1.))*.5+.5;
      }
      void main() {
        vec3 street=vec3(coord.x*4.5-2.25,coord.y*12.+3.,coord.x);
        vec3 color=sampleRoad(street);
        if (coord.y>.88) color=mix(color,sampleRoad(street-vec3(0.,12.,0.)),smoothstep(.88,1.,coord.y));
        gl_FragColor=vec4(color,1.);
      }`
  })
  const quad = new T.Mesh(new T.PlaneGeometry(2,2), shaderMat)
  quad.frustumCulled = false
  const result = ['BaseColor','MetallicRoughness','Roughness','Normal'].map((suffix,i) => {
    shaderMat.uniforms.channel.value=i
    renderer.render(quad,camera)
    const canvas = document.createElement('canvas')
    canvas.width=768
    canvas.height=2048
    canvas.getContext('2d').drawImage(renderer.domElement,0,0)
    const map = new T.CanvasTexture(canvas)
    map.wrapS=map.wrapT=T.RepeatWrapping
    texture(map,'Asphalt'+suffix)
    return map
  })
  renderer.dispose()
  result[0].colorSpace = T.SRGBColorSpace
  return new T.MeshStandardMaterial({
    map:result[0], metalness:0, roughness:1,
    metalnessMap:result[1], roughnessMap:result[1], normalMap:result[3]
  })
}

async function pavement() {
  const scene = new T.Scene()
  const {surface, reflection} = road(scene)
  const channels = scene.children.filter(o => o.isGroup)
  const covers = scene.children.filter(o => o.isMesh && Math.abs(o.position.z - 8)<.39)
  texture(channels[0].children[1].material.map,'DrainGrit')
  const origin = [0,0,0]
  const rotate = -Math.PI/2
  const run = channels.slice(6,16).map(unwrap)
  await model('Drain', {Lid:[run[0]]}, origin, rotate)
  await model('Grate', {Bars:[run[5]]}, origin, rotate)
  run.forEach((item,i) => { item.position.x=(i-4.5)*.6 })
  await model('DrainRun', {Channel:run}, origin, rotate)
  const disk = covers.find(obj => obj.geometry.type==='CylinderGeometry')
  await model('Manhole',{Cover:covers.filter(o => o.geometry.type !== 'CircleGeometry')}, [-disk.position.x,0,-disk.position.z])
  const roadTile = new T.PlaneGeometry(4.5,12,1,48).rotateX(-Math.PI/2)
  await model('Road',{Asphalt:[new T.Mesh(roadTile,bakeAsphalt(surface))]}, origin)
  reflection.dispose()
}

export async function build() {
  const lots = await residences()
  await utilities()
  await plants(lots)
  await pavement()
  for (const [map,name] of maps) {
    if (map.image.data) await save(name + '.rgba', map.image.data)
    else await saveFile(name + '.png', map.image.toDataURL().split(',')[1])
  }
  await saveMaterials([...materials.values()].map(m => ({
    name:m.name, baseColor:[...m.color.toArray(),m.opacity],
    emissive:m.emissive ? m.emissive.toArray().map(v=>v*m.emissiveIntensity) : [0,0,0],
    metallic:m.metalness ?? 0, roughness:m.roughness ?? 1,
    texture:m.map?.name || '', emissionMap:m.emissiveMap?.name || '',
    normalMap:m.normalMap?.name || '', metallicRoughnessMap:m.roughnessMap?.name || '',
    doubleSided:m.side === T.DoubleSide, alphaCutoff:m.alphaTest,
    transparent:m.transparent
  })))
}
