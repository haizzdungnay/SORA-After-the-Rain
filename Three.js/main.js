import * as THREE from 'three'
import {batch, box, mat} from './kit.js'
import {houses} from './houses.js'
import {gardens} from './gardens.js'
import {street} from './street.js'
import {road} from './road.js'
import {sunset} from './sky.js'
import {bake} from './light.js'
import {film, walk} from './camera.js'

const canvas = document.querySelector('canvas')
const status = document.querySelector('#status')
const fullscreen = document.querySelector('#fullscreen')

function start() {
  const renderer = new THREE.WebGLRenderer({canvas,powerPreference:'high-performance'})
  if (!renderer.extensions.has('EXT_color_buffer_float')) throw Error('Cần hỗ trợ WebGL2 và HDR (EXT_color_buffer_float).')
  const scene = new THREE.Scene()
  const camera = new THREE.PerspectiveCamera(64,1,.045,170)
  renderer.shadowMap.enabled=true
  renderer.shadowMap.type=THREE.PCFShadowMap
  renderer.shadowMap.autoUpdate=false
  const lots=houses(scene)
  const obstacles=street(scene,lots)
  gardens(scene,lots)
  // Both sight lines terminate at houses across a side street.
  for(const z of [-72,22]) {
    const x=z<0?4:0
    box(scene,mat(0x353843),x,-.055,z<0?-69.5:19.7,38,.098,6)
    for (let i=-1;i<=1;i++) {
      const opposite=lots[(z<0?4:14)+i].root.clone()
      opposite.rotation.set(0,z<0?0:Math.PI,0)
      opposite.position.set(x+i*7,0,z)
      scene.add(opposite)
    }
  }
  const {reflection,time,surface,grain}=road(scene)
  sunset(renderer,scene)
  bake(scene,grain)
  batch(scene)
  // The static street casts the same shadows for the reflection and main views.
  scene.traverse(o=>{
    if (!o.isPointLight) return
    o.castShadow=true
    o.shadow.mapSize.set(512,512)
    o.shadow.bias=-.0006
    o.shadow.normalBias=.025
    o.shadow.radius=1.8
    o.shadow.intensity=.83
  })
  renderer.shadowMap.needsUpdate=true
  // ponytail: one local cubemap for glazing and metal. Add probes per block if the route grows.
  const alley=new THREE.WebGLCubeRenderTarget(256,{type:THREE.HalfFloatType})
  const probe=new THREE.CubeCamera(.12,110,alley)
  probe.position.set(2,2.4,-24)
  surface.visible=false
  probe.update(renderer,scene)
  surface.visible=true
  const coated=new Set()
  scene.traverse(o=>{
    const m=o.material
    if (m?.isMeshStandardMaterial && m.roughness<.36 && !coated.has(m)) {
      coated.add(m)
      m.envMap=alley.texture
      m.envMapIntensity=m.metalness>.4?1.38:.69
      m.needsUpdate=true
    }
  })
  const update=walk(camera,canvas,obstacles)
  const render=film(renderer,camera)
  function resize() {
    camera.aspect=innerWidth/innerHeight
    camera.fov=camera.aspect<1?75:64
    camera.updateProjectionMatrix()
    const ratio=Math.min(devicePixelRatio,1.5,Math.sqrt(2073600/(innerWidth*innerHeight)))
    renderer.setPixelRatio(ratio)
    renderer.setSize(innerWidth,innerHeight,false)
    reflection.setSize(Math.round(innerWidth*ratio*.7),Math.round(innerHeight*ratio*.7))
  }
  resize()
  addEventListener('resize',resize)
  let previous=performance.now()
  function frame(now) {
    const dt=Math.min(.08,Math.max(0,(now-previous)*.001))
    previous=now
    time.value+=dt
    update(dt)
    render(scene,dt,time.value)
    requestAnimationFrame(frame)
  }
  frame(previous)
  status.hidden=true
  document.body.classList.add('ready')
  canvas.addEventListener('webglcontextlost',()=>{
    status.hidden=false
    status.textContent='Mất kết nối GPU. Tải lại trang để khôi phục cảnh.'
  })
}
fullscreen.hidden=!document.fullscreenEnabled
fullscreen.onclick=async()=>{
  try {
    if (document.fullscreenElement) await document.exitFullscreen()
    else await document.documentElement.requestFullscreen()
  } catch {
    fullscreen.title=fullscreen.ariaLabel='Trình duyệt đã chặn chế độ toàn màn hình'
  }
}
addEventListener('fullscreenchange',()=>{
  fullscreen.title=fullscreen.ariaLabel=document.fullscreenElement?'Thoát toàn màn hình':'Toàn màn hình'
})

try {
  start()
} catch(error) {
  status.textContent='Không thể dựng cảnh. '+error.message
  console.error(error)
}
