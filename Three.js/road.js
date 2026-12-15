import * as THREE from 'three'
import {Reflector} from 'three/addons/objects/Reflector.js'
import {box, cylinder, mat, lot, center, rng} from './kit.js'

function fissures(random) {
  const canvas = document.createElement('canvas')
  canvas.width = 1024
  canvas.height = 3072
  const c = canvas.getContext('2d')
  c.fillStyle = 'white'
  c.fillRect(0,0,canvas.width,canvas.height)
  function crack(x,y,angle,length,width) {
    c.beginPath()
    c.moveTo(x,y)
    const path = []
    for (let i=0;i<length;i++) {
      const a=angle+(random()-.5)*1.68
      angle+=(random()-.5)*.26
      x+=Math.cos(a)*9
      y+=Math.sin(a)*9
      c.lineTo(x,y)
      if (width>1 && random()<.045) path.push([x,y,a+1.1,i*.47,.8])
    }
    c.lineWidth=width+4
    c.strokeStyle='rgba(82,79,71,0.23)'
    c.stroke()
    c.lineWidth=width
    c.strokeStyle='#262628'
    c.stroke()
    for(const branch of path) crack(...branch)
  }
  for(let j=0;j<12;j++) crack(random()*1024,random()*3072,random()*6,38+random()*91,.76+random()*2.5)
  const map=new THREE.CanvasTexture(canvas)
  map.wrapS=map.wrapT=THREE.RepeatWrapping
  map.anisotropy=4
  return map
}

function paving(scene, random) {
  const stone = mat(0x898784,.7), concrete=mat(0x6c6c65,.85)
  const steel = mat(0x454744,.46,.65), dark=mat(0x151817)
  const rust = mat(0x534a3d,.65,.46)
  const chips = new Uint8Array(256*256*4)
  for(let i=0;i<chips.length;i+=4) {
    const k=145+random()*109
    chips.set([k,k,k,255],i)
  }
  const grit = new THREE.DataTexture(chips,256,256)
  grit.wrapS=grit.wrapT=THREE.RepeatWrapping
  grit.generateMipmaps=grit.needsUpdate=true
  grit.minFilter = THREE.LinearMipmapLinearFilter
  grit.magFilter=THREE.LinearFilter
  grit.repeat.set(1.6,3.2)
  stone.map = concrete.map = grit
  stone.bumpMap = concrete.bumpMap = grit
  stone.bumpScale = concrete.bumpScale = .006
  box(scene,concrete,0,-.31,-24,50,.12,96)
  // U channels with removable concrete lids and open slotted drain grates.
  for (const side of [-1,1]) for(let j=0;j<144;j++) {
    const s=j*.6-18
    const section=lot(scene,s,side,2.405)
    box(section,dark,0,-.115,0,.628,.05,.37)
    box(section,concrete,0,-.091,.164,.617,.18,.04)
    box(section,stone,0,-.09,-.157,.618,.18,.044)
    box(section,concrete,0,-.06,-.358,.618,.114,.36)
    if ((j+(side===1?4:0))%11===0) {
      for(let k=-9;k<=9;k++) box(section,steel,k*.031,-.017,0,.013,.033,.296)
      for(const sign of [-1,1]) box(section,rust,0,-.025,sign*.082,.601,.03,.012)
    } else {
      box(section,j%5?stone:concrete,0,-.034,0,.594,.067,.282)
      for(const sign of [-1,1]) box(section,dark,sign*.235,0,0,.024,.001,.096)
    }
  }
  // Cast-iron covers with a broken radial tread.
  for (const [s,x] of [[-8,-.65],[4.2,1.05],[16.8,-.43],[29,1.42],[44,-.87],[58,.2]]) {
    const cx=center(s)+x
    cylinder(scene,dark,cx,.001,-s,.361,.365,.006,48)
    cylinder(scene,steel,cx,.005,-s,.339,.339,.006,48)
    for(let i=0;i<48;i++) {
      const a = i*Math.PI/24
      for (const r of [.133,.209,.284]) {
        if (r<.16 && i%2===0) continue
        const t=a+r*1.6
        box(scene,steel,cx+Math.sin(t)*r,.009,-s+Math.cos(t)*r,.011,.006,.059,0,t+.45)
      }
    }
  }
  const leaves=[0x784221,0xae6434,0x65532f,0x737042].map(color=>mat(color,.54))
  const leaf = new THREE.CircleGeometry(1,6)
  for(let j=0;j<550;j++) {
    const s=random()*78-15, side=random()<.5?-1:1
    const x = (2.21-2.17*random()**5)*side
    const m=new THREE.Mesh(leaf,leaves[j%4])
    m.position.set(center(s)+x,.0025+random()*.002,-s)
    m.rotation.set(-Math.PI/2+.052*random(),0,random()*6)
    m.scale.set(.01+random()*.012,.021+random()*.035,1)
    scene.add(m)
  }
}

export function road(scene) {
  const random=rng(62889)
  paving(scene,random)
  const g=new THREE.PlaneGeometry(4.5,86,1,344)
  const p=g.attributes.position
  for(let i=0;i<p.count;i++) {
    const s=p.getY(i)+24
    p.setXY(i,p.getX(i)+center(s),s)
  }
  const surface=new Reflector(g,{textureWidth:1024,textureHeight:576,multisample:0})
  surface.rotation.x=-Math.PI/2
  const reflection=surface.getRenderTarget()
  reflection.texture.generateMipmaps=true
  reflection.texture.minFilter=THREE.LinearMipmapLinearFilter
  const mirror=surface.material.uniforms
  const grain=new THREE.DataTexture(Uint8Array.from({length:256*256*4},()=>random()*256),256,256)
  grain.wrapS=grain.wrapT=THREE.RepeatWrapping
  grain.minFilter=grain.magFilter=THREE.LinearFilter
  grain.needsUpdate=true
  const cracks=fissures(random)
  const time={value:0}
  const asphalt=mat(0x4a535b)
  asphalt.onBeforeCompile = shader => {
    Object.assign(shader.uniforms,{
      mirrorMatrix:mirror.textureMatrix, mirrorTex:mirror.tDiffuse,
      grit:{value:grain}, fissures:{value:cracks}, clock:time
    })
    shader.vertexShader = 'uniform mat4 mirrorMatrix; varying vec4 reflected; varying vec3 street;\n' +
      shader.vertexShader.replace('#include <begin_vertex>',`
        #include <begin_vertex>
        street=vec3(position.xy,uv.x);
        reflected=mirrorMatrix*vec4(position,1.);
      `)
    shader.fragmentShader = `
      uniform sampler2D mirrorTex,grit,fissures;
      uniform float clock;
      varying vec4 reflected;
      varying vec3 street;
      float noise2(vec2 p) {
        vec2 f=fract(p);
        return texture2D(grit,(floor(p)+f*f*(3.-2.*f)+.5)/256.).r;
      }
      float ripple(vec2 p) {
        vec2 v=texture2D(grit,(floor(p)+.5)/256.).xy;
        float t=fract(clock*.37+v.y);
        float d=length(fract(p)-(.24+.52*v));
        return sin((d-t*.27)*166.) * (1.-smoothstep(.0,.056,abs(d-t*.27)))
                   * (1.-t) * step(.66,v.x);
      }
    `+shader.fragmentShader.replace('#include <map_fragment>',`
        vec2 p=street.xy;
        vec2 lateral=vec2(street.z*4.5-2.25,p.y);
        vec4 sand=texture2D(grit,p*.55);
        vec4 gravel=texture2D(grit,p*.204);
        float asphaltPatch=noise2(p*vec2(1.05,.58));
        float basin=.53*asphaltPatch+.26*noise2(p*2.18)+.12*noise2(p*5.2)
                     +.055*noise2(p*15.)+.035*gravel.r;
        float rut=1.-smoothstep(.0,.32,abs(abs(lateral.x)-.77));
        basin+=.039*rut+.065*smoothstep(1.7,2.22,abs(lateral.x));
        float pool=smoothstep(.545,.587,basin);
        float damp=smoothstep(.265,.566,basin);
        float crack=texture2D(fissures,vec2(street.z,p.y/13.44)).r;
        float aggregate=.43+gravel.b*.49+sand.g*.51;
        float edge=abs(abs(lateral.x)-2.05);
        float paint=(1.-smoothstep(.024,.046,edge+.025*(gravel.r-.5)))
                   *smoothstep(.23,.59,noise2(p*2.6)+.39*sand.b-.13)
                   *smoothstep(-.1,.1,sin(p.y*.23+2.3));
        diffuseColor.rgb*=aggregate*crack*mix(1.32,.47,damp)*mix(.88,1.1,asphaltPatch);
        diffuseColor.rgb+=paint*vec3(.27,.26,.225);
        float gloss=mix(.73,.32,damp)+.22*(sand.x-.5);
        gloss=mix(gloss,.066,pool);
      `).replace('#include <roughnessmap_fragment>',`
        float roughnessFactor=gloss;
      `).replace('#include <normal_fragment_maps>',`
        vec2 asphaltSlope=(sand.xy-.5)*.54+(gravel.xy-.5)*.40;
        asphaltSlope*=1.-smoothstep(8.,30.,length(vViewPosition));
        asphaltSlope*=mix(1.,.012,pool);
        asphaltSlope+=pool*.016*vec2(ripple(p*1.16),ripple(p.yx*1.07));
        normal=normalize(normal+mat3(viewMatrix)*vec3(asphaltSlope.x,0.,asphaltSlope.y));
      `).replace('#include <opaque_fragment>',`
        vec2 uvR=reflected.xy/reflected.w;
        float grazing=1.-clamp(dot(normal,normalize(vViewPosition)),0.,1.);
        float fresnel=.126+.87*pow(grazing,2.95);
        vec2 turn=asphaltSlope*vec2(.044,.126)+.0014*(gravel.gb-.5);
        float blur=mix(5.3,2.3,damp)*(1.-.95*pool);
        vec3 incoming=textureLod(mirrorTex,uvR+turn,blur).rgb;
        float strength=mix(.092,.98,damp)*mix(.72,1.,pool)*mix(.55,1.,crack);
        outgoingLight*=.97-.29*smoothstep(1.84,2.25,abs(lateral.x));
        outgoingLight=outgoingLight*(1.-.37*pool)+incoming*fresnel*strength;
        #include <opaque_fragment>
      `)
  }
  surface.material=asphalt
  surface.receiveShadow=true
  scene.add(surface)
  return {reflection,time,surface,grain}
}
