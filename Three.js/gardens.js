import * as THREE from 'three';
import { box, cylinder, group, mat, rng, rod } from './kit.js';

// Draw a whole twig per patch so individual leaves survive at street scale.
function foliage(random, pine, flowers = false) {
  const canvas = document.createElement('canvas');
  canvas.width = canvas.height = 512;
  const ctx = canvas.getContext('2d');
  ctx.lineCap = 'round';
  function stem(x, y, u, v, radius) {
    ctx.strokeStyle = '#554535';
    ctx.lineWidth = radius;
    ctx.beginPath();
    ctx.moveTo(x, y);
    ctx.quadraticCurveTo((x+u)/2 + radius, (y+v)/2 + radius*2, u, v);
    ctx.stroke();
  }
  function leaf(x, y, angle, length, width, color) {
    ctx.save();
    ctx.translate(x, y);
    ctx.rotate(angle);
    ctx.fillStyle = color;
    ctx.beginPath();
    ctx.moveTo(0, 0);
    ctx.quadraticCurveTo(-width, -length*.6, 0, -length);
    ctx.quadraticCurveTo(width, -length*.45, 0, 0);
    ctx.fill();
    ctx.restore();
  }
  const greens = pine
    ? ['#335342','#497057','#769046','#5c7953','#789761']
    : ['#53722d','#7e963d','#79954f','#467341','#a0b957'];
  stem(256,515,239,234,11);
  for (let b=0; b<8; b++) {
    const x = 249 + (b%2 ? -1 : 1)*(160-16*b)*(.75+random()*.22);
    const y = (pine ? 245 : 322) - b*(pine ? 17 : 28) + random()*34;
    const h = 450 - b*28;
    stem(248,h,x,y,6);
    for (let i=1; i<=7; i++) {
      const t = i/7;
      const u = 248+(x-248)*t, v = h+(y-h)*t;
      const endX = u+(i%2 ? -1 : 1)*(24+random()*36), endY = v-25-random()*45;
      stem(u,v,endX,endY,2.4);
      const count = pine ? 31 : 7;
      for (let j=0; j<count; j++) {
        const f = random();
        const a = (j%2 ? -1 : 1)*(random()*1.6+.22) + (endX-u)*.013;
        leaf(u+(endX-u)*f, v+(endY-v)*f, a, 15+random()*22,
          pine ? 1.6+random()*2.3 : 8+random()*8.5, greens[Math.floor(random()*5)]);
      }
    }
    if (flowers && b%2) {
      const pink = b===3 || b===5;
      for (let i=0; i<22; i++) {
        const a = random()*Math.PI*2, r = Math.sqrt(random())*39;
        const u = x+Math.cos(a)*r, v = y+Math.sin(a)*r-21;
        for (let j=0; j<4; j++) leaf(u,v,a+j*Math.PI/2,13,9,
          pink ? (i%3 ? '#ef8faf' : '#ffc1d0') : (i%3 ? '#9998ed' : '#c9ccff'));
      }
    }
  }
  const map = new THREE.CanvasTexture(canvas);
  map.colorSpace = THREE.SRGBColorSpace;
  map.anisotropy = 4;
  return new THREE.MeshStandardMaterial({map, side:THREE.DoubleSide, alphaTest:.32, roughness:.78});
}

export function gardens(scene, lots) {
  const random = rng(31415), tau = 2*Math.PI;
  const pick = items => items[Math.floor(random()*items.length)];
  const bark = mat(0x514840), soil = mat(0x372b25);
  const paint = rng(360);
  const needles = foliage(paint,true), leaves = foliage(paint,false), blooms = foliage(paint,false,true);
  const barkCanvas = document.createElement('canvas');
  barkCanvas.width = barkCanvas.height = 128;
  const ctx = barkCanvas.getContext('2d');
  ctx.fillStyle = '#d6cec0';
  ctx.fillRect(0,0,128,128);
  for (let i=0; i<1100; i++) {
    ctx.fillStyle = i%3 ? '#50413661' : '#fffce849';
    ctx.fillRect(128*paint(),140*paint()-12,1+paint()*3,3+paint()*14);
  }
  bark.map = new THREE.CanvasTexture(barkCanvas);
  bark.map.colorSpace = THREE.SRGBColorSpace;
  const pots = [0xaa563b,0xe3cfaa,0x506c77,0x725346,0x9a6e52].map(c => mat(c,.58));
  const greens = [0x637e3b,0x91a456,0x42714c].map(c => mat(c,.54));
  for (const material of greens) material.side = THREE.DoubleSide;

  // Fold each spray along its midrib. Strap leaves bend back towards the soil.
  const patch = new THREE.PlaneGeometry(1,1,2,1).translate(0,.5,0);
  const blade = new THREE.PlaneGeometry(1,1,1,5).translate(0,.5,0);
  for (const geometry of [patch,blade]) {
    const p = geometry.attributes.position;
    for (let i=0; i<p.count; i++) {
      const x=p.getX(i), t=p.getY(i);
      if (geometry===patch) p.setZ(i,Math.abs(x)*.39);
      else p.setXYZ(i,x*Math.sin(.28+t*2.86),t*(2.3-1.55*t),t*t);
    }
    geometry.computeVertexNormals();
  }
  function spray(root,shape,material,at,w,h,depth,yaw,pitch=0,roll=0) {
    const mesh = new THREE.Mesh(shape,material);
    mesh.position.fromArray(at);
    mesh.rotation.set(pitch,yaw,roll,'YXZ');
    mesh.scale.set(w,h,depth);
    root.add(mesh);
  }

  function tree(root, pine, height) {
    let trunk = [0,0,0], radius=.165, angle=random()*tau;
    const bend = random()<.5 ? -1 : 1;
    for (let i=0; i<=10; i++) {
      const t = i/10;
      const joint = [Math.sin(t*5)*bend*.57 + random()*.16,
        height*(.26+.71*t), .19+t*.86+random()*.17];
      const next = .128*(1-t)+.018;
      rod(root,bark,trunk,joint,radius,i<4 ? 9 : 6,next);
      trunk=joint;
      radius=next;
      if (i===0) continue;
      angle += 2.4+random()*.48;
      const reach = (1-t*.74)*(pine ? 2.48 : 2.22);
      const dx = Math.cos(angle)*reach;
      const dz = i===2 ? 1.48+.43*Math.abs(Math.sin(angle)) : Math.max(-.39,Math.sin(angle)*reach);
      const rise = pine ? .05+random()*.44 : (.86+random()*.9)*(1-t*.47);
      const elbow = [joint[0]+dx*.57,joint[1]+rise*.55-.17,joint[2]+dz*.56];
      const branch = [joint[0]+dx,joint[1]+rise,joint[2]+dz];
      rod(root,bark,joint,elbow,next*.65,6,next*.48);
      rod(root,bark,elbow,branch,next*.49,6,.022);
      for (let j=-2; j<=2; j++) {
        const end = [branch[0]+j*.31+random()*.2,branch[1]+random()*(pine ? .23 : .76),
          branch[2]+(random()-.5)*.94];
        rod(root,bark,branch,end,.022,5,.009);
        const yaw = random()*tau;
        for (let k=0; k<3; k++) {
          const size = .77+random()*.7;
          spray(root,patch,pine ? needles : leaves,end,size*(pine ? 1.26 : 1),
            size*(pine ? .62 : 1.16),size,yaw+k*2.1,random()*.74+.25,(random()-.5)*1.16);
        }
      }
    }
  }

  function shrub(root,x,z,height,flower) {
    for (let i=0; i<7; i++) {
      const a = i*2.4, r = height*random()*.22;
      const base = [x+Math.cos(a)*r,height*(.19+random()*.42),z+Math.sin(a)*r];
      rod(root,bark,[x,0,z],base,height*.021,5,height*.007);
      spray(root,patch,flower && i%2===0 ? blooms : leaves,base,
        height*.56,height*.63,height*.5,a,.18+random()*.59,random()-.5);
    }
  }

  function tuft(root,x,z,height,count) {
    for (let i=0; i<count; i++) {
      const h = height*(.48+random()*.69);
      spray(root,blade,pick(greens),[x,0,z],h*.13,h,h*.67,i*2.4,random()-.5);
    }
  }

  function pot(root,x,rectangular) {
    const radius = .115+random()*.064, h = radius*(1.12+random()*.75);
    const vessel = group(root,x,0,.324);
    const clay = pick(pots);
    if (rectangular) {
      box(vessel,clay,0,h*.5,0,.66,h,.28);
      box(vessel,clay,0,h-.02,0,.7,.04,.32);
      box(vessel,soil,0,h+.003,0,.63,.01,.26);
      for (const z of [-.15,.15]) box(vessel,clay,0,h+.007,z,.7,.014,.02);
    } else {
      cylinder(vessel,clay,0,h*.5,0,radius,radius*.7,h,14);
      cylinder(vessel,clay,0,h-.021,0,radius*1.09,radius*1.08,.042,14);
      cylinder(vessel,clay,0,h-.046,0,radius*.99,radius*.99,.014,14);
      cylinder(vessel,clay,0,.011,0,radius*.86,radius*.86,.022,14);
      cylinder(vessel,soil,0,h+.003,0,radius*.91,radius*.91,.01,14);
    }
    const bed = group(vessel,0,h,0);
    bed.scale.z = .58;
    if (rectangular) {
      for (const offset of [-.21,0,.21]) shrub(bed,offset,0,.35+random()*.21,true);
    } else if (random()<.53) tuft(bed,0,0,.29+random()*.24,20);
    else shrub(bed,0,0,.39+random()*.41,random()<.6);
  }

  for (const {root,side,s,width,gateX,acX} of lots) {
    const edge=width/2-.46;
    const poles = side===1 ? [-3,21,39,57] : [-11,7,26,43,64];
    const free = x => Math.abs(x-gateX)>1.06 && poles.every(p => Math.abs(p-(s-side*x))>.64);
    // Alternate gaps in the canopy to keep the skyline open down the lane.
    const trees = side===1 ? [-11,9,25,39,57] : [-3,13,28,45,60];
    if (trees.some(end => Math.abs(end-s-width/2)<1)) {
      const x = Math.abs(-side*edge-gateX)>.9 ? -side*edge : side*edge;
      tree(group(root,x,0,-.6), side===-1, 5.35+random()*2.58);
    }
    for (let x=-edge; x<edge; x+=.7+random()*1.65) {
      if (free(x) && Math.abs(acX-x)>.69 && random()<.68) {
        const bed = group(root,x,0,-.68);
        bed.scale.z = .25;
        shrub(bed,0,0,1.24+random()*1.09,false);
      }
    }
    const dir = gateX>0 ? -1 : 1;
    const start = Math.max(1.22+random()*.44, s>0 && s<2 ? 3.24 : 0)*dir+gateX;
    const near = s>0 && s<6;
    const count = near ? 4 : random()<.19 ? 0 : 1+Math.floor(random()*4);
    const boxPlanter = (near && side===-1) || random()<.35;
    for (let i=0; i<count; i++) {
      const x=start+dir*(i*.43+(i && boxPlanter ? .22 : 0));
      if (Math.abs(x)<edge && free(x)) pot(root,x,i===0 && boxPlanter);
    }
    for (let i=0; i<6; i++) {
      const x = (random()*2-1)*edge;
      if (free(x)) tuft(root,x,.14,.055+random()*.13,7);
    }
  }
}
