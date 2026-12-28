import * as THREE from 'three'
import {FullScreenQuad} from 'three/addons/postprocessing/Pass.js'
import {center} from './kit.js'

export function walk(camera, canvas, {car,poles}) {
  const held = new Set()
  const velocity = new THREE.Vector2(), stick = new THREE.Vector2()
  const forward = new THREE.Vector3(), local = new THREE.Vector3()
  const reduce = matchMedia('(prefers-reduced-motion: reduce)').matches
  let yaw, pitch, step=0, mouse, finger, idle
  function home() {
    yaw=-.069
    pitch=.032
    camera.position.set(-.25,1.61,1.8)
    velocity.set(0,0)
    step=0
  }
  home()
  function hideTips() {
    document.body.classList.add('moving')
    clearTimeout(idle)
    idle=setTimeout(()=>document.body.classList.remove('moving'),3600)
  }
  addEventListener('keydown',event=>{
    if(event.ctrlKey || event.metaKey || event.altKey) return
    if(event.code==='KeyH' && !event.repeat) document.body.classList.toggle('clean')
    if(event.code==='KeyR') home()
    if(/^(Key[WASD]|Arrow(Left|Right|Up|Down))$/.test(event.code)) {
      held.add(event.code)
      event.preventDefault()
      hideTips()
    }
  })
  addEventListener('keyup', e=>held.delete(e.code))
  addEventListener('blur',()=>{
    held.clear()
    mouse=finger=null
    stick.set(0,0)
    velocity.set(0,0)
  })
  canvas.addEventListener('pointerdown',e=>{
    if (e.button!==0) return
    canvas.setPointerCapture(e.pointerId)
    const p={id:e.pointerId,x:e.clientX,y:e.clientY}
    if(e.pointerType==='touch' && p.x<innerWidth*.44) finger=p
    else mouse=p
    hideTips()
  })
  canvas.addEventListener('pointermove',e=>{
    if(e.pointerId===finger?.id) {
      stick.set(e.clientX-finger.x,e.clientY-finger.y).multiplyScalar(1/54).clampLength(0,1)
    }
    if (e.pointerId!==mouse?.id) return
    yaw-=(e.clientX-mouse.x)*.0031
    pitch=THREE.MathUtils.clamp(pitch-(e.clientY-mouse.y)*.0031,-1.33,1.35)
    mouse.x=e.clientX
    mouse.y=e.clientY
  })
  canvas.addEventListener('lostpointercapture',e=>{
    if (mouse?.id===e.pointerId) mouse=null
    if (finger?.id===e.pointerId) {
      stick.set(0,0)
      finger=null
    }
  })
  const p=camera.position
  return dt=>{
    const key=k=>Number(held.has(k))
    yaw+=(key('ArrowLeft')-key('ArrowRight'))*dt*1.38
    pitch=THREE.MathUtils.clamp(pitch+(key('ArrowUp')-key('ArrowDown'))*dt,-1.33,1.35)
    const side=key('KeyD')-key('KeyA')+stick.x
    const along=key('KeyW')-key('KeyS')-stick.y
    const rate=1.62/Math.max(1,Math.hypot(side,along))
    const c=Math.cos(yaw), s=Math.sin(yaw)
    forward.set((side*c-along*s)*rate,0,(-along*c-side*s)*rate)
    velocity.x=THREE.MathUtils.damp(velocity.x,forward.x,11,dt)
    velocity.y=THREE.MathUtils.damp(velocity.y,forward.z,11,dt)
    const x=p.x,z=p.z
    p.z=THREE.MathUtils.clamp(p.z+velocity.y*dt,-49,7)
    const mid=center(-p.z)
    p.x=THREE.MathUtils.clamp(p.x+velocity.x*dt,mid-1.87,mid+1.87)
    for (const pole of poles) {
      const dx=p.x-pole.position.x, dz=p.z-pole.position.z, d=Math.hypot(dx,dz)
      if (d<.5 && d>0) {
        p.x+=dx*(.5/d-1)
        p.z+=dz*(.5/d-1)
      }
    }
    car.worldToLocal(local.copy(p))
    if (Math.abs(local.x)<1.11 && Math.abs(local.z)<1.99) {
      if (1.11-Math.abs(local.x)<1.99-Math.abs(local.z)) local.x=local.x>0?1.11:-1.11
      else local.z=local.z>0?1.99:-1.99
      p.copy(car.localToWorld(local))
    }
    const dist=Math.hypot(p.x-x,p.z-z)
    const amount=reduce?0:Math.min(1,dist/Math.max(dt,.001)/1.62)
    step+=dist*4.4
    p.y=1.61+Math.sin(step*2)*.023*amount
    camera.rotation.set(pitch+Math.cos(step*2)*.0027*amount,yaw+Math.sin(step)*.004*amount,
      Math.sin(step)*.007*amount,'YXZ')
  }
}

const vs=`
  varying vec2 vUv;
  void main(){vUv=uv; gl_Position=vec4(position.xy,0.,1.);}
`

export function film(renderer,camera) {
  const hdr = new THREE.WebGLRenderTarget(1,1,{
    type:THREE.HalfFloatType, samples:4, generateMipmaps:true, minFilter:THREE.LinearMipmapLinearFilter,
    depthTexture:new THREE.DepthTexture(1,1)
  })
  const meter=()=>new THREE.WebGLRenderTarget(1,1,{type:THREE.HalfFloatType,depthBuffer:false})
  let last=meter(), next=meter(), first=true
  const uniforms={
    frame:{value:hdr.texture}, depthMap:{value:hdr.depthTexture}, exposure:{value:last.texture},
    delta:{value:0}, elapsed:{value:0}, size:{value:new THREE.Vector2()},
    lens:{value:new THREE.Vector2()}, clip:{value:new THREE.Vector2(camera.near,camera.far)}
  }
  // Meter logarithmic luminance and adapt entirely on GPU, without readPixels.
  const adapt = new FullScreenQuad(new THREE.ShaderMaterial({
    uniforms,vertexShader:vs,fragmentShader:`
      uniform sampler2D exposure,frame;
      uniform float delta;
      void main(){
        float logLum=0.;
        for(int i=0;i<8;i++) for(int j=0;j<8;j++){
          vec2 uv=(vec2(float(i),float(j))+.5)/8.;
          vec3 rgb=textureLod(frame,uv,4.).rgb;
          logLum+=log(.003+dot(rgb,vec3(.2126,.7152,.0722)));
        }
        float target=clamp(1.49*pow(.052/exp(logLum/64.),.48),.50,2.54);
        float old=texture2D(exposure,vec2(.5)).r;
        float gain=1.-exp(-delta*(target<old?3.2:1.4));
        gl_FragColor=vec4(mix(old,target,gain));
      }`
  }))
  const develop = new FullScreenQuad(new THREE.ShaderMaterial({
    uniforms, vertexShader:vs,fragmentShader:`
      varying vec2 vUv;
      uniform sampler2D frame,depthMap,exposure;
      uniform float elapsed;
      uniform vec2 size,lens,clip;
      vec3 pos(vec2 uv) {
        float z=textureLod(depthMap,uv,0.).x;
        float d=(clip.x*clip.y)/(clip.y-z*(clip.y-clip.x));
        return d*vec3((2.*uv-1.)*lens,-1.);
      }
      float ao(vec2 uv,float jitter) {
        uv=(floor(uv*size)+.5)/size;
        vec3 p=pos(uv);
        vec3 dx=pos(uv+vec2(1.,0.)/size)-p;
        vec3 dy=pos(uv+vec2(0.,1.)/size)-p;
        vec3 n=normalize(cross(dx,dy));
        if(p.z< -36.) return 1.;
        vec2 axis=vec2(cos(jitter),sin(jitter));
        float occlusion=0.;
        for (int i=0;i<14;i++) {
          axis=mat2(-.737,-.676,.676,-.737)*axis;
          float radius=(float(i)+1.)/14.;
          vec3 v=pos(uv+axis*(.004+.23*radius*radius)/(-p.z*lens))-p;
          float d=length(v);
          occlusion+=max(0.,dot(v,n)-.008)/(d+.002)*max(0.,1.-d*1.6);
        }
        return max(.36,1.-occlusion*.185);
      }
      float grain(vec2 p){return fract(52.982*fract(dot(p,vec2(.06711056,.00583715))));}
      void main(){
        vec2 q=2.*vUv-1.;
        float rr=dot(q,q);
        vec2 uv=.5+.5*q*(1.-.016*rr);
        float ev=texture2D(exposure,vec2(.5)).r;
        vec3 color=textureLod(frame,uv,0.).rgb;
        vec2 offset=q*.54*rr/size;
        color.r=textureLod(frame,uv+offset,0.).r;
        color.b=textureLod(frame,uv-offset,0.).b;
        color*=ao(uv,grain(gl_FragCoord.xy)*6.283);
        vec3 bloom=vec3(0.);
        for(int j=2;j<7;j++){
          vec3 m=textureLod(frame,uv,float(j)).rgb;
          bloom+=min(max(m-.49,vec3(0.)),vec3(5.))*.046;
        }
        color=(color+bloom)*ev*(1.-.133*rr);
        color*=mix(vec3(.65,1.035,1.23),vec3(1.02,.955,.88),smoothstep(.05,.49,dot(color,vec3(.333))));
        color=vec3(.0013,.0028,.0055)+color*(2.51*color+.03)/(color*(2.43*color+.59)+.14);
        color=pow(clamp(color,0.,1.),vec3(1./2.2));
        color=mix(color,vec3(dot(color,vec3(.23,.68,.09))),.093);
        color+=(grain(gl_FragCoord.xy+elapsed*571.)-.5)*.022;
        gl_FragColor=vec4(color,1.);
      }`
  }))
  return (scene,dt,time) => {
    const size=renderer.getDrawingBufferSize(uniforms.size.value)
    hdr.setSize(size.x,size.y)
    const scale=Math.tan(camera.fov*Math.PI/360)
    uniforms.lens.value.set(scale*camera.aspect,scale)
    uniforms.elapsed.value=time
    uniforms.delta.value=first?30:dt
    first=false
    renderer.setRenderTarget(hdr)
    renderer.render(scene,camera)
    uniforms.exposure.value=last.texture
    renderer.setRenderTarget(next)
    adapt.render(renderer)
    uniforms.exposure.value=next.texture
    renderer.setRenderTarget(null)
    develop.render(renderer)
    ;[last,next]=[next,last]
  }
}
