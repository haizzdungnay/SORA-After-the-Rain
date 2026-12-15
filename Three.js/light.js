import * as THREE from 'three'
import {lights} from './kit.js'

// ponytail: bake one diffuse bounce at 40 cm spacing for this fixed street.
// Refresh affected probes if windows or lamps become interactive.
export function bake(scene,grain) {
  const X=72, Y=32, Z=224, layer=X*Y, count=layer*Z
  const albedo = new Uint32Array(count)
  const height = new Uint8Array(X*Z)
  const incident = new Float32Array(count*4)
  const field = new Uint16Array(count*4)
  const bounds = new THREE.Box3()
  scene.updateMatrixWorld(true)
  scene.traverse(obj => {
    if (!obj.isMesh || !obj.material.isMeshStandardMaterial || obj.material.transparent || obj.material.alphaTest) return
    const g = obj.geometry
    if (g.type !== 'BoxGeometry' && g.type !== 'RoundedBoxGeometry') return
    if (!g.boundingBox) g.computeBoundingBox()
    bounds.copy(g.boundingBox).applyMatrix4(obj.matrixWorld)
    const {min, max} = bounds
    if ((max.x-min.x)*(max.y-min.y)*(max.z-min.z)<.12 || max.y<.08) return
    const rgb = obj.material.color.getHex(THREE.LinearSRGBColorSpace) || 1
    const top = Math.min(Y,Math.round(max.y*2.5))
    for (let z=Math.max(0,Math.round((min.z+68)*2.5));z<Math.min(Z,(max.z+68)*2.5);z++) {
      for (let x=Math.max(0,Math.round((min.x+12)*2.5));x<Math.min(X,(max.x+12)*2.5);x++) {
        const index = x+z*X
        height[index] = Math.max(height[index],top)
        for(let y=Math.max(0,Math.round(min.y*2.5));y<top;y++) albedo[x+y*X+z*layer]=rgb
      }
    }
  })
  for (const {position:p,color,range} of lights) {
    const cx=(p.x+12)*2.5, cy=p.y*2.5, cz=(p.z+68)*2.5, radius=range*2.5
    for(let z=Math.max(0,Math.floor(cz-radius));z<Math.min(Z,cz+radius);z++)
      for(let y=Math.max(0,Math.floor(cy-radius));y<Math.min(Y,cy+radius);y++)
        for(let x=Math.max(0,Math.floor(cx-radius));x<Math.min(X,cx+radius);x++){
          const d2 = ((x+.5-cx)**2+(y+.5-cy)**2+(z+.5-cz)**2)*.16
          if (d2>=range*range) continue
          const i=(x+y*X+z*layer)*4
          const weight = (1-d2/(range*range))**2 / (1.35+d2)
          incident[i]+=color.r*weight
          incident[i+1]+=color.g*weight
          incident[i+2]+=color.b*weight
        }
  }
  // Highest horizon angle in each sector approximates the visible sky fraction.
  const directions=[-1,1,-X,X,-X-1,X-1,-X+1,X+1]
  for(let z=0;z<Z;z++) for(let x=0;x<X;x++) for(let y=0;y<Y;y++) {
    let sky=0
    for (const step of directions) {
      let slope=0
      for(let k=1;k<=16;k*=2) {
        const sample=x+X*z+k*step
        if (Math.abs(sample%X-x)>k) break
        const h = height[sample] || 0
        slope = Math.max(slope,(h-y-.5)/k)
      }
      sky += 1/(1+slope*slope)
    }
    incident[4*(x+y*X+z*layer)+3]=.19+.81*sky/8
  }
  const half = THREE.DataUtils.toHalfFloat
  for(let z=0;z<Z;z++) for(let x=0;x<X;x++) for(let y=0;y<Y;y++) {
    const i=x+y*X+z*layer
    let r=0,g=0,b=0
    if (!albedo[i]) {
      for(const step of [-1,1,-X,X,-layer,layer]) {
        for(let j=1;j<=12;j++) {
          if ((step===-1 && j>x) || (step===1 && j+x>=X) || (step===X && j+y>=Y)) break
          const floor = step===-X && j>y
          const surface = floor ? 0x151518 : albedo[i+step*j]
          if (!surface) continue
          const k=(i+step*(j-1))*4
          const sky=incident[k+3]
          const w=.125/(255*(1+.025*j*j))
          r+=w*(surface>>16)*(incident[k]+.59*sky)
          g+=w*((surface>>8)&255)*(incident[k+1]+.69*sky)
          b+=w*(surface&255)*(incident[k+2]+sky)
          break
        }
      }
    }
    field[4*i]=half(.56*incident[4*i]+r)
    field[4*i+1]=half(.56*incident[4*i+1]+g)
    field[4*i+2]=half(.56*incident[4*i+2]+b)
    field[4*i+3]=half(incident[4*i+3])
  }
  const gi = new THREE.Data3DTexture(field,X,Y,Z)
  gi.type = THREE.HalfFloatType
  gi.minFilter = gi.magFilter = THREE.LinearFilter
  gi.needsUpdate = true
  const materials = new Set()
  scene.traverse(o => { if (o.material?.isMeshStandardMaterial) materials.add(o.material) })
  for (const m of materials) {
    const prepare = m.onBeforeCompile
    const key = m.customProgramCacheKey()
    m.customProgramCacheKey = () => key
    m.onBeforeCompile = (shader,renderer) => {
      prepare.call(m,shader,renderer)
      shader.uniforms.probes = {value:gi}
      shader.uniforms.weather = {value:grain}
      shader.fragmentShader = 'uniform highp sampler3D probes; uniform sampler2D weather;\n' + shader.fragmentShader.replace(
        '#include <lights_physical_fragment>', `
          vec3 wp = cameraPosition - (vViewPosition * mat3(viewMatrix));
          vec3 wn = normal * mat3(viewMatrix);
          // Rain streaks and splash marks stay at world scale on differently sized walls.
          if (roughness>.45 && abs(wn.y)<.72 && wp.y>0.) {
            vec2 plane=vec2(wp.z+wp.x,wp.y);
            float pores=textureLod(weather,plane*.56,0.).g;
            float run=textureLod(weather,plane*vec2(.25,.008),0.).r;
            float blotch=textureLod(weather,plane*.014,0.).g;
            float dirt=.42*pores+.22*run+.36*blotch;
            float moss=1.-smoothstep(.04,.44,wp.y+.47*(dirt-.5));
            diffuseColor.rgb*=mix(vec3(1.),vec3(.46,.54,.34),moss);
            diffuseColor.rgb*=.63+.66*dirt;
            roughnessFactor=clamp(roughnessFactor+.3*(dirt-.5)-.25*moss,.25,1.);
          }
          #include <lights_physical_fragment>
        `).replace('#include <lights_fragment_maps>', `
          #include <lights_fragment_maps>
          vec4 bounce = texture(probes,(wp + .27*wn + vec3(12.,0.,68.))/vec3(28.8,12.8,89.6));
          irradiance = irradiance * bounce.a + bounce.rgb;
          iblIrradiance *= bounce.a;
          radiance *= mix(.4,1.,bounce.a);
        `)
    }
  }
}
