import * as THREE from 'three'
import {rng} from './kit.js'

// Static dusk. Integrate the volume once into HDR cubemap faces shared by
// the view, planar reflections and Three's prefiltered environment lighting.
export function sunset(renderer, scene) {
  const random = rng(3087)
  const noise = new THREE.Data3DTexture(Uint8Array.from({length: 64 ** 3}, () => random()*256),64,64,64)
  noise.format = THREE.RedFormat
  noise.wrapS = noise.wrapT = noise.wrapR = THREE.RepeatWrapping
  noise.minFilter = noise.magFilter = THREE.LinearFilter
  noise.needsUpdate = true
  const material = new THREE.ShaderMaterial({
    uniforms: {cloudNoise:{value:noise}},
    side: THREE.BackSide,
    vertexShader: `
      varying vec3 ray;
      void main() {
        ray = position;
        gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.);
      }`,
    fragmentShader: `
      precision highp sampler3D;
      uniform sampler3D cloudNoise;
      varying vec3 ray;
      const vec3 sun = vec3(-.041,.125,-.991);
      float n(vec3 p) {return textureLod(cloudNoise,p/64.,0.).r-.5;}
      float cloud(vec3 p) {
        // A chain of anvils with higher, sunlit turrets over the east roofline.
        vec3 a = vec3(p.x,p.y,abs(p.z));
        float d = length((a-vec3(1.7,1.83,8.1))*vec3(.54,1.,.75))-.89;
        d = min(d,length(a-vec3(1.47,2.9,8.1))-.99);
        d = min(d,length(a-vec3(.58,2.35,8.1))-.67);
        d = min(d,length(a-vec3(1.93,2.28,7.65))-.91);
        d = min(d,length((a-vec3(-2.65,1.42,6.9))*vec3(.61,1.,.85))-.68);
        d = min(d,length(a-vec3(-2.5,1.99,7.))-.73);
        d = min(d,length((vec3(abs(p.x),p.y,p.z)-vec3(9.,1.55,0.))*vec3(.6,1.,.19))-1.33);
        if (d > 1.15) return d;
        vec3 q = p*2.49;
        d += n(q)*.98 + n(q*2.27)*.47 + n(q*5.4)*.27
             + n(q*12.1)*.11 + n(q*29.)*.061 + n(q*65.)*.027;
        return d;
      }
      void main() {
        vec3 r = normalize(ray);
        float y = max(r.y,0.);
        float forward = max(0.,-r.z);
        float aureole = max(0.,dot(sun,r));
        vec3 sky = mix(vec3(1.66,.361,.144),vec3(.382,.176,.354),smoothstep(.1,.34,y));
        sky = mix(sky,vec3(.047,.156,.41),smoothstep(.235,.49,y));
        sky = mix(sky,vec3(.007,.028,.108),smoothstep(.42,.93,y));
        sky = mix(sky*.65+vec3(.005,.012,.08),sky,forward);
        sky += vec3(2.63,.81,.158)*pow(aureole,155.);
        if (y>.04) {
          vec3 w = (r / y)*vec3(3.,31.,13.);
          float cirrus = n(w)*.57 + n(w*2.2)*.25 + n(w*5.)*.11 + n(w*11.)*.065;
          sky += vec3(.52,.103,.072)*smoothstep(.02,.315,cirrus)*smoothstep(.06,.23,y);
        }
        if (r.y < .005) sky = mix(vec3(.043,.052,.083),sky,smoothstep(-.06,.005,r.y));
        if (r.y > .003 && r.y < .72) {
          float t = 3. + .067*fract(dot(gl_FragCoord.xy,vec2(.754877,.56984)));
          vec4 sum = vec4(0.);
          for(int j=0; j<92; j++) {
            vec3 p = r*t;
            float d = cloud(p);
            if (d<.09) {
              float density = smoothstep(0.,.29,.09-d);
              vec3 beam=vec3(-.92,.27,-.25);
              float tau = max(.0,.09-cloud(p+beam*.13))
                        + max(.0,.135-cloud(p+beam*.33))
                        + max(.0,.145-cloud(p+beam*.65))
                        + max(.0,.18-cloud(p+beam*1.2));
              float light = exp(-tau*3.4);
              float crest = smoothstep(.6,3.6,p.y);
              vec3 shade = mix(vec3(.055,.033,.116),vec3(.178,.073,.162),crest);
              vec3 lit = shade + vec3(2.42,.44,.129)*(.39+.61*forward)*light
                       + vec3(.061,.058,.118)*(.45+n(p*5.))*crest;
              float absorb = (1.-sum.a)*(1.-exp(-density*.56));
              sum += vec4(lit,1.)*absorb;
            }
            t += max(.075,d*.52);
            if (sum.a>.995 || t>14.) break;
          }
          sky = mix(sky,sky*(1.-sum.a)+sum.rgb,smoothstep(0.,.127,y));
        }
        gl_FragColor = vec4(sky,1.);
      }`
  })
  const volume = new THREE.Scene()
  const dome = new THREE.Mesh(new THREE.BoxGeometry(2,2,2),material)
  volume.add(dome)
  const cube = new THREE.WebGLCubeRenderTarget(768,{type:THREE.HalfFloatType, depthBuffer:false})
  new THREE.CubeCamera(.1,5,cube).update(renderer,volume)
  dome.geometry.dispose()
  material.dispose()
  noise.dispose()
  scene.background = scene.environment = cube.texture
  scene.environmentIntensity = .53
  scene.fog = new THREE.FogExp2(0x7987ab, .0116)
  scene.add(new THREE.HemisphereLight(0x89bbff,0x536994,1.04))
  const sun = new THREE.DirectionalLight(0xffad75,.92)
  sun.position.set(-16,18,-68)
  sun.target.position.set(0,0,-22)
  sun.castShadow = true
  sun.shadow.mapSize.set(2048,2048)
  Object.assign(sun.shadow.camera,{left:-28,right:28,top:25,bottom:-25,near:1,far:110})
  sun.shadow.normalBias = .026
  sun.shadow.bias = -.00016
  scene.add(sun,sun.target)
}
