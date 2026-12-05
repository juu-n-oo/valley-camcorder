"use strict";

globalThis.Valley = (() => {
  const clamp = (n, low, high) => Math.min(high, Math.max(low, n));
  const mix = (a, b, t) => a + (b - a) * t;
  const smooth = (a, b, x) => {
    const t = clamp((x - a) / (b - a), 0, 1);
    return t * t * (3 - 2 * t);
  };
  const plus = (a, b) => a.map((v, i) => v + b[i]);
  const minus = (a, b) => a.map((v, i) => v - b[i]);
  const times = (a, n) => a.map(v => v * n);
  const dot = (a, b) => a[0]*b[0] + a[1]*b[1] + a[2]*b[2];
  const cross = (a, b) => [a[1]*b[2] - a[2]*b[1], a[2]*b[0] - a[0]*b[2], a[0]*b[1] - a[1]*b[0]];
  const unit = v => times(v, 1 / (Math.hypot(...v) || 1));
  const white = [1, 1, 1];
  const whiteMesh = [1, 1, 1, 1];
  const rgb = hex => [(hex >> 16) / 255, ((hex >> 8) & 255) / 255, (hex & 255) / 255];
  const identity = new Float32Array([1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1]);
  const waterRipples = { limit:28, life:3.8, origin:.11, speed:1.42, boost:.71 };
  const cutoutLayout = { slots:5 };

  function setFrustum(planes,vp) {
    let i=0;
    for(let row=0;row<3;row++) for(const sign of [-1,1]) {
      const x=vp[3]+sign*vp[row], y=vp[7]+sign*vp[row+4], z=vp[11]+sign*vp[row+8];
      const scale=1/Math.hypot(x,y,z);
      planes[i++]=x*scale;
      planes[i++]=y*scale;
      planes[i++]=z*scale;
      planes[i++]=(vp[15]+sign*vp[row+12])*scale;
    }
  }

  function visibleBounds(bounds,planes) {
    if(!bounds) return true;
    const {min,max}=bounds;
    for(let i=0;i<planes.length;i+=4) {
      const x=planes[i], y=planes[i+1], z=planes[i+2];
      if(x*(x<0 ? min[0] : max[0])+y*(y<0 ? min[1] : max[1])+z*(z<0 ? min[2] : max[2])+planes[i+3]<-.0001) return false;
    }
    return true;
  }

  function random(seed) {
    return () => {
      seed = (Math.imul(1664525, seed) + 1013904223) >>> 0;
      return seed / 4294967296;
    };
  }

  function multiply(a, b, m = new Float32Array(16)) {
    for (let c = 0; c < 16; c += 4) {
      for (let r = 0; r < 4; r++) {
        m[c+r] = a[r]*b[c] + a[r+4]*b[c+1] + a[r+8]*b[c+2] + a[r+12]*b[c+3];
      }
    }
    return m;
  }

  function transform(at, pitch = 0, yaw = 0, roll = 0, size = 1) {
    const cp = Math.cos(pitch), sp = Math.sin(pitch);
    const cy = Math.cos(yaw), sy = Math.sin(yaw);
    const cr = Math.cos(roll), sr = Math.sin(roll);
    return new Float32Array([
      (cy*cr + sy*sp*sr)*size, cp*sr*size, (-sy*cr + cy*sp*sr)*size, 0,
      (-cy*sr + sy*sp*cr)*size, cp*cr*size, (sy*sr + cy*sp*cr)*size, 0,
      sy*cp*size, -sp*size, cy*cp*size, 0,
      ...at, 1
    ]);
  }

  function direction(m, [x, y, z]) {
    return [m[0]*x + m[4]*y + m[8]*z, m[1]*x + m[5]*y + m[9]*z, m[2]*x + m[6]*y + m[10]*z];
  }
  const point = (m, v) => plus(direction(m, v), [m[12], m[13], m[14]]);

  function camera(at, yaw, pitch, fov, aspect, roll = 0) {
    const toWorld = transform(at, pitch, -yaw, roll);
    const right = [toWorld[0], toWorld[1], toWorld[2]];
    const up = [toWorld[4], toWorld[5], toWorld[6]];
    const back = [toWorld[8], toWorld[9], toWorld[10]];
    const view = new Float32Array([
      right[0], up[0], back[0], 0, right[1], up[1], back[1], 0, right[2], up[2], back[2], 0,
      -dot(right, at), -dot(up, at), -dot(back, at), 1
    ]);
    const near = 0.045, far = 850;
    const half = Math.tan(fov * Math.PI / 360);
    const projection = new Float32Array([
      1 / (half * aspect), 0, 0, 0, 0, 1 / half, 0, 0,
      0, 0, (far + near) / (near - far), -1, 0, 0, 2 * far * near / (near - far), 0
    ]);
    return {
      at, toWorld, projection, vp: multiply(projection, view), forward: times(back, -1),
      axes: new Float32Array([...right, ...up, ...times(back, -1)]), frustum: [half * aspect, half], near, far
    };
  }

  class Builder {
    vertices = [];
    indices = [];

    vertex(p, n = [0, 1, 0], uv = [0, 0], tint = white) {
      const index = this.vertices.length / 11;
      this.vertices.push(...p, ...n, ...uv, ...tint);
      return index;
    }

    triangle(a, b, c, tint = white) {
      const n = unit(cross(minus(b, a), minus(c, a)));
      this.indices.push(...[a,b,c].map(p => this.vertex(p, n, [0,0], tint)));
    }

    quad(points, tint = white, normal = null, uvs = [[0,0],[1,0],[1,1],[0,1]]) {
      const n = normal || unit(cross(minus(points[1], points[0]), minus(points[2], points[0])));
      const [a,b,c,d] = points.map((p, i) => this.vertex(p, n, uvs[i], tint));
      this.indices.push(a, b, c, a, c, d);
    }

    box(center, size, tint = white, radius = 0, rotation = null, segments = 1) {
      const half = times(size, .5);
      const r = Math.min(radius, ...half);
      const longAxis = segments>1 ? size.indexOf(Math.max(...size)) : -1;
      const stops = axis => {
        const h=half[axis], inner=h-r, count=axis===longAxis ? segments : 1;
        const row=Array.from({length:count+1},(_,i)=>mix(-inner,inner,i/count));
        return r ? [-h,...row,h] : row;
      };
      const orient = rotation ? transform(center, ...rotation) : null;
      for (let axis = 0; axis < 3; axis++) {
        const u = (axis + 1) % 3, v = (axis + 2) % 3;
        const us = stops(u), vs = stops(v);
        for (const sign of [-1, 1]) {
          const rows = vs.map((vv, j) => us.map((uu, i) => {
            let p = [0, 0, 0];
            p[axis] = sign * half[axis]; p[u] = uu; p[v] = vv;
            let n = [0, 0, 0];
            n[axis] = sign;
            if (r) {
              const inside = p.map((value, k) => clamp(value, -half[k]+r, half[k]-r));
              n = unit(minus(p, inside));
              p = plus(inside, times(n, r));
            }
            return this.vertex(orient ? point(orient, p) : plus(center, p),
              orient ? direction(orient, n) : n, [i/(us.length-1), j/(vs.length-1)], tint);
          }));
          for (let j = 1; j < vs.length; j++) {
            for (let i = 1; i < us.length; i++) {
              const a = rows[j-1][i-1], b = rows[j-1][i], c = rows[j][i], d = rows[j][i-1];
              this.indices.push(...(sign > 0 ? [a,b,c,a,c,d] : [a,c,b,a,d,c]));
            }
          }
        }
      }
    }

    cylinder(a, b, ra, rb, tint = white, sides = 10, caps = true, segments = 1) {
      const axis = unit(minus(b, a));
      const u = unit(cross(axis, Math.abs(axis[1]) > .9 ? [1,0,0] : [0,1,0]));
      const v = cross(axis, u);
      const sidesAt = [], normals = [], slope = (ra-rb)/Math.max(.0001,Math.hypot(...minus(b,a)));
      for (let i = 0; i <= sides; i++) {
        const phase = 2 * Math.PI * i / sides;
        const n = plus(times(u, Math.cos(phase)), times(v, Math.sin(phase)));
        sidesAt.push(n);
        normals.push(unit(plus(n,times(axis,slope))));
      }
      let lower = null;
      for(let j=0;j<=segments;j++) {
        const t=j/segments, center=a.map((x,i)=>mix(x,b[i],t)), radius=mix(ra,rb,t);
        const upper=sidesAt.map((n,i)=>this.vertex(plus(center,times(n,radius)),normals[i],[i/sides,t],tint));
        if(lower) for(let i=0;i<sides;i++) this.indices.push(lower[i],lower[i+1],upper[i+1],lower[i],upper[i+1],upper[i]);
        lower=upper;
      }
      if (!caps) return;
      for (const [center, radius, normal] of [[a, ra, times(axis,-1)], [b, rb, axis]]) {
        const root = this.vertex(center, normal, [.5,.5], tint);
        const rim = [];
        for (let i = 0; i < sides; i++) {
          const phase = 2 * Math.PI * i / sides;
          const x = Math.cos(phase), y = Math.sin(phase);
          rim.push(this.vertex(plus(center, plus(times(u, radius*x), times(v, radius*y))), normal, [.5+x*.5,.5+y*.5], tint));
        }
        for (let i = 0; i < sides; i++) this.indices.push(root, rim[i], rim[(i+1)%sides]);
      }
    }

    ellipsoid(center, size, tint = white, rotation = null, slices = 14, rings = 9) {
      const orient = rotation ? transform(center, ...rotation) : null;
      const base = this.vertices.length / 11;
      for (let j = 0; j <= rings; j++) {
        const angle = Math.PI * j / rings;
        for (let i = 0; i <= slices; i++) {
          const phase = 2 * Math.PI * i / slices;
          const v = [Math.sin(angle)*Math.cos(phase), Math.cos(angle), Math.sin(angle)*Math.sin(phase)];
          const p = v.map((n, k) => n * size[k]);
          const n = unit(v.map((value, k) => value / size[k]));
          this.vertex(orient ? point(orient, p) : plus(center, p),
            orient ? direction(orient, n) : n, [i/slices, 1-j/rings], tint);
        }
      }
      for (let j = 0; j < rings; j++) {
        for (let i = 0; i < slices; i++) {
          const a = base + j*(slices+1) + i, b = a + slices + 1;
          this.indices.push(a, b, a+1, a+1, b, b+1);
        }
      }
    }
  }

  const screenVertex = `#version 300 es
    out vec2 uv;
    void main() {
      vec2 p = vec2((gl_VertexID << 1) & 2, gl_VertexID & 2);
      uv = p;
      gl_Position = vec4(p * 2.0 - 1.0, 0.0, 1.0);
    }`;

  const meshInputs = `
    layout(location=0) in vec3 aPosition;
    layout(location=1) in vec3 aNormal;
    layout(location=2) in vec2 aUV;
    layout(location=3) in vec3 aTint;
    layout(location=4) in vec3 aDisplacement;
    layout(location=5) in vec2 aDamageUV;
  `;

  const hashGLSL = `
    float hash(vec2 p) {
      vec3 q = fract(vec3(p.xyx) * .1031);
      q += dot(q, q.yzx + 33.33);
      return fract((q.x + q.y) * q.z);
    }
    float noise(vec2 p) {
      vec2 i = floor(p), f = fract(p);
      f = f*f*(3.0-2.0*f);
      return mix(mix(hash(i),hash(i+vec2(1,0)),f.x), mix(hash(i+vec2(0,1)),hash(i+1.0),f.x), f.y);
    }`;

  const skyFragment = `#version 300 es
    precision highp float;
    in vec2 uv;
    out vec4 pixel;
    uniform mat3 uAxes;
    uniform vec2 uFrustum;
    uniform float uTime;
    uniform float uMirror;
    uniform float uSubmerged;
    ${hashGLSL}
    void main() {
      vec3 d = normalize(uAxes * vec3((uv*2.0-1.0)*uFrustum, 1.0));
      d.y *= uMirror;
      vec3 sky = mix(vec3(.918,.925,.910), vec3(.661,.742,.785), smoothstep(-.02,.82,d.y));
      vec2 p = d.xz / max(.16, .24+d.y) * 3.0 + vec2(uTime*.007, .7);
      float clouds = noise(p)*.65 + noise(p*2.07)*.24 + noise(p*4.21)*.11;
      sky = mix(sky, vec3(.973,.969,.944), smoothstep(.33,.75,clouds)*.73);
      float glare = pow(max(0.0,dot(d, normalize(vec3(-.57,.69,-.43)))), 10.0);
      float sunDot=dot(d,normalize(vec3(-.57,.69,-.43)));
      float disc=smoothstep(cos(.011),cos(.004),sunDot);
      sky += vec3(1.0,.88,.64)*(glare*.16+disc*1.65);
      vec3 water = mix(vec3(.126,.177,.125),vec3(.36,.41,.28),smoothstep(-.62,.78,d.y));
      pixel = vec4(mix(sky,water,uSubmerged), 1);
    }`;

  const meshStyle = canopy => canopy ? `
    const highp int uMaterial = 4;
    const vec4 uProp = vec4(0.0);` : `
    uniform highp int uMaterial;
    uniform vec4 uProp;`;

  const maxSkinJoints = 128;
  const meshVertex = (canopy = false, skinned = false, instanced = false) => `#version 300 es
    precision highp float;
    ${meshInputs}
    ${skinned ? `
      layout(location=6) in uvec4 aJoints;
      layout(location=7) in vec4 aWeights;
      layout(location=8) in vec3 aEyeBlink;
      layout(location=9) in vec3 aEyeGazeX;
      layout(location=10) in vec3 aEyeGazeY;
      layout(location=11) in vec3 aEyeColor;
      layout(location=12) in vec3 aEyeNormal;
      uniform vec3 uEyeMorph;
      uniform bool uDualSkin15;
      vec3 rotateSkin15(vec4 q,vec3 p){return p+2.0*cross(q.xyz,cross(q.xyz,p)+q.w*p);}
      layout(std140) uniform JointPalette { mat4 uJoints[${maxSkinJoints}]; };
    ` : ""}
    ${meshStyle(canopy)}
    ${instanced ? "layout(location=8) in mat4 aInstance;" : canopy ? "const mat4 uModel = mat4(1.0);" : "uniform mat4 uModel;"}
    uniform mat4 uVP;
    uniform float uTime;
    uniform vec3 uEye;
    uniform vec4 uTubeShape;
    uniform vec4 uDentAnchors[2];
    uniform vec4 uDentPressure[2];
    uniform vec3 uSleeve[5];
    uniform bool uArmIK;
    uniform int uHairContact;
    uniform float uHairFloor;
    uniform vec4 uHairSpheres[4];
    out vec3 vP;
    out vec3 vNormal;
    out vec3 vLocal;
    out vec2 vUV;
    out vec2 vDamageUV;
    out vec3 vTint;
    void main() {
      ${instanced ? "mat4 uModel=aInstance;" : ""}
      vec3 local = aPosition + aDisplacement;
      vec3 normal = aNormal;
      ${skinned ? "local += aEyeBlink*uEyeMorph.x + aEyeGazeX*uEyeMorph.y + aEyeGazeY*uEyeMorph.z; normal += aEyeNormal*uEyeMorph.x;" : ""}
      if (uMaterial == 16 || uMaterial == 55) {
        float t = aPosition.z, r = 1.0-t;
        vec3 center = r*r*r*uSleeve[0]+3.0*r*r*t*uSleeve[1]+3.0*r*t*t*uSleeve[2]+t*t*t*uSleeve[3];
        vec3 slope = r*r*(uSleeve[1]-uSleeve[0])+2.0*r*t*(uSleeve[2]-uSleeve[1])+t*t*(uSleeve[3]-uSleeve[2]);
        if (uArmIK) {
          vec3 upper = uSleeve[1]-uSleeve[0], fore = uSleeve[3]-uSleeve[1];
          vec3 bend = normalize(upper)+normalize(fore);
          if (dot(bend,bend)<.001) bend=normalize(fore);
          bend *= .31*min(length(upper),length(fore));
          bool shoulder = t<.5;
          vec3 a = shoulder ? uSleeve[0] : uSleeve[1];
          vec3 b = shoulder ? uSleeve[0]+upper*.33 : uSleeve[1]+bend;
          vec3 c = shoulder ? uSleeve[1]-bend : uSleeve[2];
          vec3 d = shoulder ? uSleeve[1] : uSleeve[3];
          float s = shoulder ? t*2.0 : (t-.5)*2.0, v = 1.0-s;
          center = v*v*v*a+3.0*v*v*s*b+3.0*v*s*s*c+s*s*s*d;
          slope = v*v*(b-a)+2.0*v*s*(c-b)+s*s*(d-c);
        }
        vec3 tangent = normalize(slope);
        vec3 width = mix(vec3(1.0,0.0,0.0),uSleeve[4],smoothstep(.57,1.0,t));
        width -= tangent*dot(width,tangent);
        if (dot(width,width)<.001) width=cross(tangent,abs(tangent.y)<.8 ? vec3(0.0,1.0,0.0) : vec3(0.0,0.0,1.0));
        width = normalize(width);
        vec3 depth = cross(tangent,width);
        local = center+aPosition.x*width+aPosition.y*depth;
        normal = normalize(aNormal.x*width+aNormal.y*depth);
      }
      if (uProp.x > .5 && uProp.x < 2.5) {
        bool tent = uProp.x < 1.5;
        float panel = sin(clamp(aUV.x/(tent ? 1.9 : 1.3),0.0,1.0)*3.141593);
        float radius = length(local.xz);
        float slack = tent ? smoothstep(.06,.75,local.y)*smoothstep(.06,.54,radius) : smoothstep(.15,1.05,radius);
        float wind = sin(uTime*2.2+local.x*4.4+local.z*3.3+uProp.y);
        wind = wind*.067 + sin(uTime*4.7-local.z*7.1+local.x*4.0)*.027;
        local += aNormal*wind*slack*panel*uProp.z;
      } else if (uProp.x > 2.5 && uProp.x < 3.5) {
        float fold = .70*sin(aPosition.x*17.1+aPosition.z*11.3)*cos(aPosition.z*13.7-aPosition.x*8.1)
                   + .30*sin(aPosition.z*29.8-aPosition.x*17.6);
        float slack = uTubeShape.w;
        local.xz *= 1.0+((1.0-uProp.z)*.036+slack*.012)*fold;
        local.y += ((1.0-uProp.z)*.076+slack*.048)*fold;
        float scaleY = max(.10,length(uModel[1].xyz));
        float span = clamp((.52-aPosition.z/uTubeShape.x)/1.51,0.0,1.0);
        float hang = span*span*(3.0-2.0*span)*uTubeShape.y;
        float flutter = sin(uTime*5.5+aPosition.x*7.7-aPosition.z*4.8+uProp.y);
        float pullX = .037*flutter-.37*local.x;
        float pullY = -(.46+.036*flutter+.037*fold)/scaleY;
        float pullZ = uTubeShape.x*.54;
        local += vec3(pullX,pullY,pullZ)*hang;
        float slope = -6.0*span*(1.0-span)*uTubeShape.y/(1.51*uTubeShape.x);
        normal.x /= 1.0-.37*hang;
        normal.z = (normal.z-slope*(pullX*normal.x+pullY*normal.y))/(1.0+pullZ*slope);
        normal /= vec3(dot(uModel[0].xyz,uModel[0].xyz),dot(uModel[1].xyz,uModel[1].xyz),dot(uModel[2].xyz,uModel[2].xyz));
        float spread = uTubeShape.z;
        float edge = smoothstep(.36,.99,length(aPosition.xz)/uTubeShape.x);
        local.xz *= 1.0+spread*(.057+.034*fold);
        local.y += edge*spread*(.028+.063*max(0.0,flutter))/scaleY;
      }
      if (mod(uProp.w,4.0) > .5) {
        for (int i=0; i<2; i++) {
          vec4 anchor = uDentAnchors[i], press = uDentPressure[i];
          if (anchor.w > .001) {
            float dent = 1.0-smoothstep(0.0,anchor.w,length(aPosition-anchor.xyz));
            local -= press.xyz*press.w*dent*dent;
          }
        }
      }
      ${skinned ? `
        if(uDualSkin15){
          vec4 real=vec4(0.0),dual=vec4(0.0),ref=uJoints[aJoints.x][0];
          for(int i=0;i<4;i++){vec4 r=uJoints[aJoints[i]][0],d=uJoints[aJoints[i]][1];float w=aWeights[i]*(dot(ref,r)<0.0?-1.0:1.0);real+=r*w;dual+=d*w;}
          float L=max(length(real),.00000001);real/=L;dual/=L;dual-=real*dot(real,dual);
          vec3 translation=2.0*(real.w*dual.xyz-dual.w*real.xyz+cross(real.xyz,dual.xyz));
          local=rotateSkin15(real,local)+translation;normal=rotateSkin15(real,normal);
        }else{
        mat4 skin = aWeights.x*uJoints[aJoints.x] + aWeights.y*uJoints[aJoints.y]
                  + aWeights.z*uJoints[aJoints.z] + aWeights.w*uJoints[aJoints.w];
        local = (skin*vec4(local,1.0)).xyz;
        mat3 basis = mat3(skin);
        normal = aWeights.x>.9999 ? basis*normal : (abs(determinant(basis))>.00001 ? transpose(inverse(basis))*normal : basis*normal);
        }
      ` : ""}
      vec4 p = uModel * vec4(local,1.0);
      if(uHairContact!=0){
        for(int pass=0;pass<3;pass++){
          for(int i=0;i<4;i++){vec3 d=p.xyz-uHairSpheres[i].xyz;float L=length(d),R=uHairSpheres[i].w;if(L<R)p.xyz=uHairSpheres[i].xyz+d/max(.000001,L)*R;}
          p.y=max(p.y,uHairFloor);
          for(int i=0;i<4;i++){vec3 d=p.xyz-uHairSpheres[i].xyz;float rr=uHairSpheres[i].w*uHairSpheres[i].w-d.y*d.y,dd=dot(d.xz,d.xz);if(rr>0.0&&dd<rr)p.xz=uHairSpheres[i].xz+(dd>.00000001?d.xz/sqrt(dd):vec2(1.0,0.0))*sqrt(rr);}
        }
      }

      if (uMaterial == 4 || uMaterial == 51) {
        float taper = sin(aUV.y * 1.36);
        p.x += sin(uTime*1.4+p.z*.23+p.x*.14)*.085*taper;
        p.z += cos(uTime*.87+p.x*.14)*.06*taper;
      }
      if (uMaterial == 5) {
        vec2 away = p.xz-uEye.xz;
        float d = length(away), stem = aUV.y*aUV.y;
        float brush = (1.0-smoothstep(.13,.71,d))*stem;
        p.xz += vec2(sin(uTime*2.38+p.z*.56),cos(uTime*1.5+p.x*.53))*.061*stem;
        p.xz += away/max(.06,d)*brush*.19;
        p.y -= brush*.086;
      }
      vP = p.xyz;
      vLocal = aPosition;
      vNormal = mat3(uModel) * normal;
      vUV = aUV;
      vDamageUV = aDamageUV;
      vTint = aTint${skinned ? " + aEyeColor*smoothstep(0.0,.45,uEyeMorph.x)" : ""};
      gl_Position = uVP * p;
    }`;

  const meshFragment = (canopy = false) => `#version 300 es
    precision highp float;
    ${meshStyle(canopy)}
    in vec3 vP;
    in vec3 vNormal;
    in vec3 vLocal;
    in vec2 vUV;
    in vec2 vDamageUV;
    in vec3 vTint;
    out vec4 pixel;
    uniform vec3 uEye;
    ${canopy ? "const vec4 uColor = vec4(1.0);" : "uniform vec4 uColor;"}
    uniform float uTime;
    uniform float uBelt;
    uniform vec4 uEyeSurface15;
    uniform vec4 uEyeMetric15;
    uniform vec4 uHoles[${cutoutLayout.slots}];
    uniform sampler2D uClothMask;
    uniform int uReflect;
    ${canopy ? "const int uHand = 0;" : "uniform int uHand;"}
    uniform int uRoomCount;
    uniform vec4 uRoomData[10];
    uniform vec4 uRoomBounds[10];
    uniform float uSubmerged;
    uniform sampler2D uSand;
    uniform sampler2D uStone;
    uniform sampler2D uLeafLitter;
    uniform sampler2D uBark;
    uniform sampler2D uLeaves;
    uniform highp sampler2DArray uFinishes;
    uniform sampler2D uFabric;
    uniform sampler2D uVinyl;
    uniform sampler2D uSkin;
    uniform float uCharacterShade;
    uniform sampler2D uPlastic;
    uniform sampler2D uRoadLabels;
    uniform sampler2D uCctv;
    uniform int uCctvChannel;
    uniform sampler2D uLobbyPrint;
    uniform float uFace21;
    uniform sampler2D uFaceBase21;
    uniform sampler2D uFaceOverlay21;
    uniform vec4 uFaceMap21;
    uniform float uFaceGate21;
    uniform vec4 uBlastLight;
    ${hashGLSL}

    vec3 rock(vec3 p, vec3 n) {
      p.y += p.x*.17+p.z*.10;
      vec3 w = pow(abs(n), vec3(3.0));
      w /= max(.01, w.x+w.y+w.z);
      return texture(uStone,p.zy*vec2(.52,.32)).rgb*w.x
        + texture(uStone,p.xz*.54).rgb*w.y + texture(uStone,p.xy*vec2(.52,.32)).rgb*w.z;
    }

    vec2 faceUV(vec3 p, vec3 n) {
      return abs(n.y)>.63 ? p.xz : vec2(abs(n.x)>abs(n.z) ? p.z : p.x,p.y);
    }

    vec3 finish(vec2 uv, float layer) {
      return texture(uFinishes,vec3(uv,layer)).rgb;
    }

    float cameraStamp(vec2 uv) {
      vec2 p=(uv-vec2(.05,.875))*vec2(160.0,120.0);
      if(p.x<0.0 || p.x>=24.0 || p.y<0.0 || p.y>=5.0) return 0.0;
      ivec2 cell=ivec2(p);
      int col=cell.x%4, letter=cell.x/4;
      if(col==3) return 0.0;
      const int glyphs[7]=int[7](31015,11245,24557,0,31599,11415,29671);
      int symbol=letter==5 ? 4+uCctvChannel : letter;
      return float((glyphs[symbol] >> (cell.y*3+2-col)) & 1);
    }

    void main() {
      if (uReflect == 1 && vP.y < -.045) discard;
      vec3 n = normalize(vNormal);
      if (uProp.x > .5) {
        vec3 facet = normalize(cross(dFdx(vP),dFdy(vP)));
        float faceting = uProp.x > 2.5 && uProp.x < 3.5 ? .29 : .53;
        n = normalize(mix(n,facet*(dot(n,facet)<0.0 ? -1.0 : 1.0),faceting));
      }
      vec3 light = uHand == 1 ? normalize(vec3(-.4,.86,-.27)) : normalize(vec3(-.57,.69,-.43));
      vec3 toward = normalize(uEye-vP);
      float diffuse = max(0.0, dot(n,light));
      float ambient = .68 + .13*max(n.y,0.0);
      vec3 c = vTint * uColor.rgb;
      if(uEyeSurface15.x>.5){
        // R19: a head-curved aperture. Outside pixels are discarded, so no skin panel can show.
        vec2 uv=vUV;float u=clamp(uv.x,0.0,1.0);
        float blink=clamp(uEyeSurface15.y,0.0,1.0);
        float neutralTop=1.487+.023*u;
        float neutralBottom=1.453+.002*u+.008*pow(u,8.0);
        float height=neutralTop-neutralBottom;
        float center=.46+.10*sin(3.141593*u);
        float top=mix(1.0,center,blink),bottom=center*blink;
        float width=abs(uEyeMetric15.x);
        float edge=min(min(uv.x,1.0-uv.x)*width,min(uv.y-bottom,top-uv.y)*height);
        float aa=max(.00006,fwidth(edge));
        float inside=smoothstep(-aa,aa,edge)*(1.0-smoothstep(.985,1.0,blink));
        float lower=1.0-smoothstep(.00055,.0010,min((uv.y-bottom)*height,min(uv.x,1.0-uv.x)*width));
        float extension=max(0.0,uv.x-1.0);
        float upperY=top+extension*.90;
        float lashWidth=.00135*(1.0-smoothstep(1.0,1.18,uv.x));
        float upper=1.0-smoothstep(lashWidth,lashWidth+aa,abs(uv.y-upperY)*height);
        upper*=smoothstep(-.02,0.0,uv.x)*(1.0-smoothstep(1.17,1.19,uv.x));
        float ink=max(lower*inside,upper);
        vec2 pupil=vec2((uv.x-uEyeMetric15.z)*uEyeMetric15.x,
          neutralBottom+uv.y*height-1.482)-uEyeSurface15.zw;
        float ring=1.0-smoothstep(.00065,.00115,abs(length(pupil)-.0145));
        ink=max(ink,ring*inside);
        if(max(inside,upper)<.002)discard;
        c=mix(mix(vTint,vec3(.98,.985,.98),inside),vec3(.035,.026,.023),ink);
      }
      float opacity = uColor.a;
      if(uMaterial == 33) {
        vec2 edge=vUV*2.0-1.0;
        float line=.90+.10*cos(vUV.y*1130.97);
        float grain=hash(floor(vUV*vec2(240,180))+floor(uTime*18.0));
        float vignette=1.0-.22*dot(edge,edge)*.5;
        float gray=.018+grain*.010;
        if(uCctvChannel>0) {
          vec2 uv=vUV+edge*dot(edge,edge)*.014;
          uv.x+=.0017*sin(vUV.y*83.0+uTime*5.0);
          gray=.045+.80*dot(texture(uCctv,uv).rgb,vec3(.299,.587,.114))+.051*(grain-.5);
          gray=mix(gray,.88,cameraStamp(vUV));
        }
        float glare=pow(max(0.0,dot(n,normalize(light+toward))),44.0);
        pixel=vec4(vec3(.87,.99,.94)*gray*line*vignette+vec3(.09)*glare,1);
        return;
      }
      if(uMaterial==53){
        if(!gl_FrontFacing)discard;
        float rim=pow(1.0-abs(dot(n,toward)),3.0);
        float spec=pow(max(0.0,dot(n,normalize(light+toward))),100.0);
        vec3 sky=mix(vec3(.20,.44,.34),vec3(.85,.95,1.0),smoothstep(-.2,.8,n.y));
        pixel=vec4(c*(.76+.24*diffuse)+sky*rim*.30+vec3(.98,1.0,.97)*spec*.85,
                   clamp(.12+rim*.50+spec*.58,.10,.90)*uColor.a);return;
      }
      if(uMaterial==57){pixel=vec4(c,1);return;}
      if(uFace21>.5){
        vec4 pigment22=texture(uFaceBase21,vUV);
        if(uFace21>3.5){pixel=vec4(uFace21<4.5?pigment22.rgb:uFace21<5.5?n*.5+.5:vTint,1);return;}
        float skin22=uFace21>2.5?0.0:smoothstep(.45,.55,vTint.r);
        vec3 hairNormal22=n;
        if(skin22<.99){
          vec3 dp1=dFdx(vP),dp2=dFdy(vP);vec2 du1=dFdx(vUV),du2=dFdy(vUV);
          vec3 t=dp1*du2.y-dp2*du1.y,b=dp2*du1.x-dp1*du2.x;
          t-=n*dot(n,t);b-=n*dot(n,b);
          t=length(t)>1e-8?normalize(t):normalize(cross(n,abs(n.y)<.9?vec3(0,1,0):vec3(1,0,0)));b=length(b)>1e-8?normalize(b):cross(n,t);
          vec3 detail22=texture(uRoadLabels,vUV).xyz*2.0-1.0;
          hairNormal22=normalize(n*max(.3,detail22.z)+.24*(t*detail22.x+b*detail22.y));
        }
        float skinLight22=mix(.88,1.035,smoothstep(-.55,.82,dot(n,light)));
        float hairLight22=mix(.72,1.08,smoothstep(-.65,.85,dot(hairNormal22,light)));
        float rough22=clamp(pigment22.a,.32,.90);
        float shine22=pow(max(0.0,dot(hairNormal22,normalize(light+toward))),mix(44.0,10.0,rough22));
        vec3 shadow22=mix(vec3(.94,.88,.84),vec3(1.0),smoothstep(-.7,.55,dot(n,light)));
        vec3 skinColour22=pigment22.rgb*skinLight22*mix(vec3(1.0),shadow22,.32);
        vec3 hairColour22=pigment22.rgb*hairLight22+vec3(.40,.22,.105)*shine22*.52;
        c=mix(hairColour22,skinColour22,skin22);
        if(uFace21<1.5){
          vec2 faceUV21=vLocal.xy*uFaceMap21.xy+uFaceMap21.zw;
          vec4 paint22=texture(uFaceOverlay21,faceUV21);
          float ownership22=skin22*(1.0-smoothstep(.02,.04,vLocal.z));
          // RGB is premultiplied. Transparent pixels expose one continuous UV skin.
          c=c*(1.0-paint22.a*ownership22)+paint22.rgb*ownership22;
        }
        pixel=vec4(c,1);return;
      }
      if(uMaterial==56){
        float neckLight22=mix(.90,1.035,smoothstep(-.55,.82,dot(n,light)));
        pixel=vec4(c*neckLight22,1);return;
      }
      if(uMaterial==54){float faceLight=mix(.88,1.015,smoothstep(-.65,.85,dot(n,light)));pixel=vec4(c*mix(1.0,faceLight,uCharacterShade),1);return;}\n      if(uMaterial==52 || uMaterial==55){
        float oldShade=mix(.96,1.0,smoothstep(-.45,.55,dot(n,light)));float toonShade=mix(.70,1.035,smoothstep(-.65,.8,dot(n,light)))+.025*max(0.0,n.y);c*=mix(oldShade,toonShade,uCharacterShade);
        float ink=1.0-smoothstep(.010,.038,abs(dot(n,toward)));c=mix(c,vec3(.065,.065,.055),ink*.52);
        pixel=vec4(c,1);return;
      }
      float fray = 0.0;
      if (mod(uProp.w,4.0) > 1.5) {
        if (vDamageUV.x >= 0.0) {
          if (texture(uClothMask,vDamageUV).r > .5) discard;
          float rim = max(max(textureOffset(uClothMask,vDamageUV,ivec2(-2,0)).r,
                              textureOffset(uClothMask,vDamageUV,ivec2(2,0)).r),
                          max(textureOffset(uClothMask,vDamageUV,ivec2(0,-2)).r,
                              textureOffset(uClothMask,vDamageUV,ivec2(0,2)).r));
          fray = rim*(.46+.54*noise(vLocal.xz*184.0+vLocal.xy*173.0));
        }
      } else if (mod(uProp.w,4.0) > .5) {
        for (int i=0; i<${cutoutLayout.slots}; i++) {
          vec4 hole = uHoles[i];
          if (hole.w <= .001) continue;
          vec3 offset = vLocal-hole.xyz;
          float d = length(offset);
          if (d > hole.w*1.40) continue;
          float ragged = (.77+.28*noise(vLocal.xz*96.0+vLocal.xy*76.0))*hole.w;
          if (d < ragged) discard;
          fray = max(fray,1.0-smoothstep(ragged,ragged+hole.w*.23,d));
        }
      }

      if (uMaterial == 1) {
        float wet = 1.0-smoothstep(-.11,.34,vP.y);
        vec2 bend = vec2(sin(vP.z*5.4-uTime*1.9),sin(vP.x*4.1+uTime*2.3))*.014;
        vec2 grain = vP.xz*.72+bend*step(vP.y,-.004);
        vec3 fine = texture(uSand,grain).rgb;
        vec3 coarse = texture(uSand,vec2(grain.y,-grain.x)*.78+vec2(.27,.53)).rgb;
        float grainBlend = noise(vP.xz*.36);
        vec3 sand = mix(fine,coarse,smoothstep(.24,.76,grainBlend)*.70);
        float mottling = noise(vP.xz*.29)*.20+.91;
        vec3 ground = sand * vec3(1.14,1.11,1.052) * mottling;
        if (vUV.x > .001) {
          vec2 litterUV = vP.xz*.81;
          vec3 litter = texture(uLeafLitter,litterUV).rgb;
          vec3 brokenLeaves = texture(uLeafLitter,vec2(litterUV.y,-litterUV.x)*.62).rgb;
          float shade = .77+.24*noise(vP.xz*.17)+.15*grainBlend;
          vec3 soil = mix(litter,brokenLeaves,grainBlend*.68)*shade;
          ground = mix(ground,soil,vUV.x);
        }
        c *= ground;
        if (wet > .001) {
          c *= mix(vec3(1.0),vec3(.70,.71,.61),wet);
          if (vP.y < 0.0) {
            vec2 p = vP.xz;
            float a = sin(p.x*6.3+p.y*4.0 + sin(p.y*7.1+uTime*1.8)*1.6-uTime);
            float b = sin(p.y*7.0-p.x*3.3+sin(p.x*5.0-uTime)*1.8+uTime*1.3);
            float caustic = pow(1.0-abs(a*b), 12.0)*.115*exp(vP.y*mix(1.70,.59,uSubmerged));
            c += vec3(.89,.87,.59)*caustic;
          }
        }
        c *= ambient + diffuse*.34;
      } else if (uMaterial == 2) {
        float stratum = .83 + .25*noise(vec2(vP.y*.93 + vP.z*.17, vP.x*.23));
        float stain = smoothstep(.51,.80,noise(vP.xz*.32 + vP.y*.18));
        float lichen = smoothstep(.52,.78,noise(vP.xz*.64+vec2(vP.y*.41)))*(.27+.73*max(n.y,0.0));
        c *= rock(vP,n)*stratum*mix(vec3(1.07,1.01,.99),vec3(.58,.69,.47),stain*.37+lichen*.38);
        float fault = smoothstep(.70,.89,noise(vec2(vP.z*3.8+vP.x*2.1 + .54*sin(vP.y*.87),vP.y*.26)));
        float damp = mix(.56,1.0,smoothstep(-.10,.66,vP.y));
        c *= (.61 + diffuse*.81) * damp * (1.0-fault*.31);
      } else if (uMaterial == 3) {
        vec2 barkUV=vec2(vUV.x, vP.y*.52);
        vec3 bark=texture(uBark,barkUV).rgb;
        c *= bark*(.74 + diffuse*.52);
      } else if (uMaterial == 4 || uMaterial == 51) {
        vec4 leaf = texture(uLeaves,vUV);
        if (uMaterial==4 && leaf.a < .45) discard;
        vec3 tones = mix(vec3(.68,.80,.76),vec3(1.03,1.00,.86),vUV.y);
        c *= leaf.rgb*tones*(.50 + .28*abs(dot(n,light)) + .26*vUV.y);
        c += leaf.rgb*vec3(1.0,.92,.64)*pow(max(0.0,dot(-toward,light)),3.0)*.14;
      } else if (uMaterial == 5) {
        c *= .60 + .17*vUV.y + .34*abs(dot(n,light));
      } else if (uMaterial == 14) {
        float fibers = noise(vP.xz*vec2(44.0,96.0));
        c *= (.75+diffuse*.22)*(.83+fibers*.23);
      } else if (uMaterial == 13) {
        vec2 uv = faceUV(vP,n);
        vec3 grain = finish(uv*vec2(2.14,.48),0.0);
        float patina = .88+.18*noise(uv*vec2(1.49,.78));
        c *= (.54+grain*.69)*patina*(.64+.43*diffuse);
      } else if (uMaterial == 6) {
        float rim = pow(1.0-abs(dot(n,toward)),3.0);
        float line = pow(max(0.0,sin(vLocal.x*48.0+vLocal.z*9.0)),20.0);
        c = mix(c, vec3(.76,.91,.97), rim*.85 + .04);
        opacity *= .26 + rim*.67 + line*.10;
      } else if (uMaterial == 9) {
        float rib = smoothstep(.27,.37,fract((vLocal.z + uBelt)/.0136));
        float grain = noise(vLocal.xz*1490.0)*.025;
        c *= ambient + diffuse*.19;
        c += (rib*.027 + grain)*max(.19,n.y);
      } else if (uMaterial == 10 || uMaterial == 16) {
        float weave = dot(texture(uFabric,vUV).rgb,vec3(.299,.587,.114));
        float under = dot(n,toward)<0.0 ? .69 : 1.0;
        float crease = .88+.22*noise(vLocal.xz*17.0+vLocal.y*19.0);
        c *= (.52+weave*.75)*(.59+diffuse*.47+.17*max(0.0,n.y))*under*crease;
        c += vec3(.067,.065,.058)*pow(1.0-abs(dot(n,toward)),3.0);
      } else if (uMaterial == 11) {
        float film = dot(texture(uVinyl,vUV).rgb,vec3(.299,.587,.114));
        float halfAngle = max(0.0,dot(n,normalize(light+toward)));
        float shine = pow(halfAngle,58.0);
        float edge = pow(1.0-max(0.0,dot(n,toward)),4.0);
        c *= (.57+film*.52)*(.62+.52*diffuse);
        c += vec3(.93,.96,.98)*(shine*.39+pow(halfAngle,14.0)*.047+edge*.087);
      } else if (uMaterial == 12) {
        vec3 scuffs = texture(uPlastic,vUV).rgb;
        float shine = pow(max(0.0,dot(n,normalize(light+toward))),36.0);
        float edge = pow(1.0-max(0.0,dot(n,toward)),3.8);
        float grain = noise(vLocal.xz*453.0+vLocal.y*317.0);
        float wear = smoothstep(.60,.84,noise(vLocal.xz*vec2(198.0,77.0)+vLocal.y*68.0));
        c *= (.50+scuffs*.72)*(.64+.41*diffuse+.11*max(0.0,n.y))*(.94+grain*.10);
        c += vec3(.90,.93,.86)*(shine*.24+edge*.059+wear*.024);
      } else if (uMaterial == 7) {
        vec2 skinUV = vec2(.50+.48*cos(vUV.x*6.283185),vUV.y*1.13);
        vec3 skin = texture(uSkin,skinUV).rgb;
        vec3 tone = clamp(skin/vec3(.765,.556,.431),vec3(.73),vec3(1.26));
        float flush = noise(vLocal.xz*51.0+vLocal.y*27.0);
        float pores = noise(vLocal.xz*956.0+vLocal.y*234.0);
        float wrapped = clamp((dot(n,light)+.34)/1.34,0.0,1.0);
        float shade = .52+.48*wrapped+.13*max(0.0,n.y);
        float sheen = pow(max(0.0,dot(n,normalize(light+toward))),38.0);
        float vein = smoothstep(.68,.94,noise(vLocal.xz*vec2(87.0,14.0)+vLocal.y*29.0));
        float rim = pow(1.0-max(0.0,dot(n,toward)),2.8);
        c *= mix(vec3(1),tone,.93)*shade*(.93+pores*.126);
        c += vec3(.087,.029,.020)*(flush-.43)+vec3(.126,.102,.084)*sheen;
        c += vec3(.072,.025,.013)*rim*(.34+.66*wrapped);
        c = mix(c,c*vec3(.91,.99,.99),vein*.46);
      } else if (uMaterial == 46) {
        float pulp = noise(vLocal.xz*179.0+vLocal.y*130.0);
        float grain = noise(vLocal.xz*vec2(36.0,221.0)+vLocal.y*195.0);
        float age = noise(vLocal.xz*8.3+vLocal.y*11.6);
        c *= (.57+diffuse*.43+.17*max(n.y,0.0))*(.83+.12*pulp+.09*grain+.045*age);
      } else if (uMaterial == 47) {
        vec3 halfAngle = normalize(light+toward);
        float polish = pow(max(dot(n,halfAngle),0.0),42.0);
        float brushed = noise(vec2(vUV.x*32.0,vUV.y*1180.0));
        float fresnel = pow(1.0-abs(dot(n,toward)),3.5);
        c = c*(.59+.37*diffuse+.12*max(n.y,0.0))*(.94+.11*brushed);
        c += vec3(.30,.32,.33)*(polish*.54+.25*fresnel);
      } else if (uMaterial == 15) {
        float gloss = pow(max(0.0,dot(n,normalize(light+toward))),51.0);
        c *= .69+.36*diffuse;
        c += vec3(.20,.16,.15)*gloss;
      } else if (uMaterial == 17 || uMaterial == 18) {
        bool brick = uMaterial == 18;
        vec2 uv = brick ? vec2(abs(n.x)>abs(n.z) ? vP.z : vP.x,vP.y)*vec2(4.5,13.8) : vUV*vec2(7.1,9.4);
        float row = floor(uv.y);
        uv.x += mod(row,2.0)*.5;
        vec2 cell = floor(uv), edge = .5-abs(fract(uv)-.5);
        vec2 aa = max(vec2(.012),fwidth(uv));
        float joint = 1.0-smoothstep(.027,.048+max(aa.x,aa.y)*.60,min(edge.x,edge.y));
        float worn = noise(vP.xz*1.23+vP.y*.71)*.13 + noise(vP.xz*51.0+vP.y*38.0)*.08;
        float shade = .76+.18*hash(cell)+worn;
        vec2 face=faceUV(vP,n);
        vec3 fired=finish(face*vec2(3.7,5.1),2.0);
        float grit=dot(fired,vec3(.299,.587,.114));
        vec3 block = brick ? c*shade*vec3(1.045,.91,.80) : c*shade*mix(vec3(.92,.88,.81),vec3(1.04,1.02,.94),hash(cell+.45));
        block *= .69+grit*.65;
        vec3 mortar = brick ? vec3(.48,.444,.397) : vec3(.42,.40,.354);
        c = mix(block,mortar,joint*(1.0-smoothstep(.32,1.0,max(aa.x,aa.y)))*.72);
        c *= ambient+diffuse*.29;
      } else if (uMaterial == 19 || uMaterial == 22) {
        bool asphalt = uMaterial == 22;
        vec2 q = abs(n.y)>.60 ? vP.xz : vec2(abs(n.x)>abs(n.z) ? vP.z : vP.x,vP.y);
        vec3 aggregate = texture(uSand,q*(asphalt ? 1.91 : .69)).rgb;
        float spots = noise(q*3.5)*.16+noise(q*19.6)*.18;
        float moisture = noise(q*.35+vec2(.17,-.22))*.16;
        c *= (.65+aggregate*.32+spots-moisture)*(ambient+diffuse*.34)*(asphalt ? .86 : 1.03);
      } else if (uMaterial == 25) {
        vec2 q = faceUV(vP,n);
        vec3 plaster = finish(q*1.22,1.0);
        float wash = .90+noise(q*.76)*.12+noise(q*8.0)*.05;
        c *= (.47+plaster*.73)*wash*(.88+.19*diffuse);
      } else if (uMaterial == 58 || uMaterial == 59) {
        vec3 base23=texture(uFaceBase21,vUV).rgb;
        vec2 rm23=texture(uFaceOverlay21,vUV).rg;
        if(uMaterial==59){
          float l23=dot(base23,vec3(.299,.587,.114));
          base23=mix(base23,vec3(.99,.98,.94)*min(1.0,l23*1.42+.12),vTint.r*.88);
        }
        vec3 nm23=texture(uRoadLabels,vUV).xyz*2.0-1.0;
        vec3 dx23=dFdx(vP),dy23=dFdy(vP);
        vec2 ux23=dFdx(vUV),uy23=dFdy(vUV);
        float det23=ux23.x*uy23.y-ux23.y*uy23.x;
        vec3 tx23=dx23*uy23.y-dy23*ux23.y;
        vec3 by23=-dx23*uy23.x+dy23*ux23.x;
        if(abs(det23)>.00000001&&dot(tx23,tx23)>.00000001&&dot(by23,by23)>.00000001){
          tx23=normalize(tx23)*sign(det23);by23=normalize(by23)*sign(det23);
          n=normalize(n*.84+(tx23*nm23.x+by23*nm23.y+n*nm23.z)*.16);
        }
        vec3 face23=dot(n,toward)<0.0?-n:n;
        float diffuse23=max(0.0,dot(face23,light));
        vec3 r23=reflect(-toward,face23);
        float sky23=smoothstep(-.05,.18,r23.y);
        float leaves23=noise(r23.xz*8.0)*.65+noise(r23.xz*27.0)*.35;
        vec3 env23=mix(mix(vec3(.12,.15,.12),vec3(.36,.41,.32),leaves23),vec3(.76,.81,.82),sky23);
        float fresnel23=pow(1.0-max(0.0,dot(face23,toward)),4.0);
        float gloss23=pow(max(0.0,dot(face23,normalize(light+toward))),mix(95.0,12.0,rm23.r));
        c=base23*(.78+diffuse23*.23);
        c=mix(c,env23,(.055+.25*fresnel23)*mix(1.0,.45,rm23.r)+rm23.g*.16);
        c+=env23*gloss23*(.10+rm23.g*.12);
      } else if (uMaterial == 60 || uMaterial == 61) {
        c=texture(uClothMask,vUV).rgb*(.77+.24*diffuse);
        if(uMaterial==61)c+=vec3(.14,.11,.08)*pow(max(0.0,dot(n,normalize(light+toward))),48.0);
      } else if (uMaterial == 39 || uMaterial == 40 || uMaterial == 41 || uMaterial == 45 || uMaterial == 48) {
        vec3 face = dot(n,toward)<0.0 ? -n : n;
        vec3 reflected = reflect(-toward,face);
        float horizon = noise(reflected.xz*3.1+vP.xz*.018)*.19+.025;
        float sky = smoothstep(horizon-.08,horizon+.10,reflected.y);
        float leaves = noise(reflected.xz*8.0+reflected.y*3.4)*.63+noise(reflected.xz*31.0)*.37;
        vec3 grove = mix(vec3(.115,.139,.116),vec3(.355,.414,.303),leaves);
        vec3 daylight = mix(grove,mix(vec3(.62,.68,.69),vec3(.83,.86,.85),smoothstep(.1,.71,reflected.y)),sky);
        daylight = mix(vec3(.23,.21,.18),daylight,smoothstep(-.55,-.065,reflected.y));
        float facing = max(dot(face,toward),0.0);
        float fresnel = pow(1.0-facing,3.8);
        float gloss = pow(max(0.0,dot(face,normalize(light+toward))),56.0);
        if(uMaterial == 39) {
          float flake = noise(vLocal.xz*153.0+vLocal.y*93.0)*.04;
          c *= (.92+flake)*(ambient+diffuse*.24);
          c = mix(c,daylight,.065+.36*fresnel);
          c += daylight*gloss*.13;
        } else if(uMaterial == 40) {
          c *= .47+daylight*.68+diffuse*.23;
          c += daylight*(.13+.18*fresnel+gloss*.22);
        } else if(uMaterial == 41) {
          c = mix(c*.77,daylight,.42+fresnel*.50);
          opacity *= .58+.29*fresnel+.10*sky;
        } else {
          float ribs = .88+.12*smoothstep(-.55,.4,cos(vUV.x*143.0)*cos(vUV.y*88.0));
          c *= ribs*(.66+.24*diffuse);
          c = mix(c,daylight,.08+.27*fresnel);
          c += vec3(.43,.45,.41)*gloss*.28;
          if(uMaterial == 48) opacity *= .64+.26*fresnel;
        }
      } else if (uMaterial == 42) {
        vec2 q = vLocal.xy*420.0+vLocal.z*vec2(280.0,410.0);
        vec2 warp = vec2(noise(q*.095),noise(q*.11+2.7))-.5;
        float fiber = noise(q*vec2(.47,1.75)+warp*3.0)*.55+noise(q*2.8)*.45;
        float burl = noise(q*.28+warp*3.0);
        float figure = smoothstep(.22,.78,burl*.38+fiber*.62);
        c *= mix(vec3(.57,.42,.33),vec3(1.30,1.04,.86),figure);
        c *= ambient+diffuse*.28;
        c += vec3(.115,.092,.065)*pow(max(0.0,dot(n,normalize(light+toward))),47.0);
      } else if (uMaterial == 49) {
        float grain=noise(vLocal.xy*180.0+vLocal.z*vec2(151.0,177.0));
        c *= (.92+grain*.10)*(ambient+diffuse*.32);
        c += vec3(.10,.105,.10)*pow(max(0.0,dot(n,normalize(light+toward))),18.0);
      } else if (uMaterial == 50) {
        vec2 q=vLocal.xz*355.0+vLocal.y*vec2(287.0,327.0);
        float fibers=noise(q)*.70+noise(q*2.7+8.1)*.30;
        c *= mix(.37,1.48,smoothstep(.40,.65,fibers))*(ambient+diffuse*.24);
      } else if (uMaterial == 43) {
        vec2 q = vLocal.xz*321.0+vLocal.y*vec2(277.0,319.0);
        float grain = noise(q)*.067+noise(q*.38)*.030;
        float pinholes = 0.0;
        if(vUV.x > 10.0) {
          vec2 cells = vec2(vUV.x-16.0,vUV.y)*309.0;
          pinholes = 1.0-smoothstep(.073,.19,length(fract(cells)-.5));
          pinholes *= 1.0-smoothstep(.23,.86,length(fwidth(cells)));
        }
        c *= (.949+grain-pinholes*.32)*(ambient+diffuse*.32);
        c += vec3(.061,.054,.045)*pow(max(0.0,dot(n,normalize(light+toward))),30.0);
      } else if (uMaterial == 44) {
        float tread = smoothstep(.57,.76,fract(vUV.x*62.0+abs(vUV.y-.5)*.69));
        float grit = noise(vLocal.yz*143.0+vLocal.x*93.0);
        c *= (.76+grit*.26-tread*.25)*(ambient+diffuse*.32);
        c += vec3(.025,.027,.026)*pow(1.0-abs(dot(n,toward)),3.0);
      } else if (uMaterial == 20) {
        float flute = .5+.5*cos(vUV.x*26.0);
        float seam = smoothstep(.90,1.0,fract(vUV.y*3.9));
        float age = .82+.24*noise(vP.xz*5.2+vP.y*6.1);
        float dust = noise(vP.xz*31.0+vP.y*12.0);
        c *= (.67 + flute*.34 - seam*.075 + dust*.09)*age*(ambient+diffuse*.41);
        c += vec3(.39,.43,.45)*pow(max(0.0,dot(normalize(light+toward),n)),31.0)*(.04+flute*.075);
      } else if (uMaterial == 21) {
        float t = uTime, apron = smoothstep(1.02,1.18,vUV.y);
        vec2 p = vec2(vUV.x,vUV.y);
        float channels = noise(vec2(p.x*12.0+noise(p*1.2)*.77,p.y*3.4-t*3.9));
        float streaks = noise(vec2(p.x*41.0,p.y*8.1-t*8.7));
        float bubbles = noise(vec2(p.x*8.0+p.y*6.9,p.y*31.0-t*6.9));
        float froth = smoothstep(.24,.87,channels*.55+streaks*.26+bubbles*.31);
        float foamEdge = 1.0-smoothstep(1.30,1.83,p.y+noise(p*9.0)*.27);
        c *= mix(vec3(.28,.37,.34),vec3(.90,.94,.93),froth*.88 + .06);
        c += vec3(.17,.19,.16)*(1.0-apron)*smoothstep(.74,.95,streaks);
        if(apron>.01) {
          if(foamEdge<.09 || froth<.38+(1.0-foamEdge)*.29) discard;
          c = mix(c,vec3(.83,.89,.87),foamEdge*.62);
        }
      } else if (uMaterial == 23) {
        c *= texture(uRoadLabels,vUV).rgb*(.83+diffuse*.21);
      } else if (uMaterial == 34) {
        c *= texture(uLobbyPrint,vUV).rgb*(.78+diffuse*.25);
      } else if (uMaterial == 24 || uMaterial == 32) {
        float fresnel = pow(1.0-abs(dot(n,toward)),2.8);
        float smudge = noise(vP.xz*13.0+vP.y*17.0)*.10;
        c = mix(c*vec3(.65,.74,.72),vec3(.74,.78,.78),fresnel*.64+.17+smudge);
        opacity *= uMaterial == 32 ? .57+.24*fresnel+smudge : .23+.55*fresnel+smudge;
      } else if (uMaterial == 26) {
        vec2 q=vUV*vec2(6.9,1.33);
        q.y+=hash(vec2(floor(q.x),7.1))*.93;
        vec2 d=.5-abs(fract(q)-.5);
        float timber=hash(floor(q));
        vec3 grain=finish(vec2(q.x*.48+timber,q.y*.82-timber*.59),0.0);
        float feather=clamp(max(fwidth(q.x),fwidth(q.y)),.008,.053);
        float joint=1.0-smoothstep(.004,.018+feather,min(d.x,d.y));
        float gloss=pow(max(0.0,dot(n,normalize(light+toward))),23.0);
        float sheen=pow(1.0-max(dot(n,toward),0.0),3.6);
        c *= (.65+.11*timber+grain*.46)*(1.0-.24*joint);
        c += vec3(.15,.13,.105)*gloss+vec3(.045,.043,.037)*sheen;
      } else if (uMaterial == 27) {
        vec2 p=vec2(abs(n.x)>abs(n.z) ? vP.z : vP.x,vP.y)*vec2(3.8,3.35);
        vec2 q=fract(p)-.5;
        q.x-=.055*sin(q.y*6.283);
        vec2 bloom=q-vec2(.022,.126);
        float r=length(bloom), theta=atan(bloom.y,bloom.x);
        float petals=1.0-smoothstep(.133,.177,r+.025*cos(theta*5.0));
        float core=1.0-smoothstep(.029,.052,r);
        float stem=(1.0-smoothstep(.006,.022,abs(q.x)))*(1.0-smoothstep(.045,.10,q.y));
        vec2 leaf=vec2(abs(q.x)-.079,q.y+.169+q.x*.79);
        float leaves=1.0-smoothstep(.72,1.0,length(leaf/vec2(.081,.038)));
        c *= (.93+noise(p*18.3)*.082)*(.91+diffuse*.17);
        c=mix(c,c*vec3(.67,.81,.62),max(stem*.36,leaves*.54));
        c=mix(c,c*vec3(.96,.67,.64),petals*.58+core*.28);
      } else if (uMaterial == 28 || uMaterial == 35 || uMaterial == 36) {
        bool floorTile=abs(n.y)>.61;
        bool bathFloor=uMaterial==35;
        bool diningFloor=uMaterial==36;
        vec2 p=bathFloor ? vUV*5.4 : diningFloor ? vUV*2.45 :
          (floorTile ? vP.xz : vec2(abs(n.x)>abs(n.z) ? vP.z : vP.x,vP.y))*(floorTile ? 6.0 : 3.3);
        vec2 cell=floor(p), q=fract(p), d=.5-abs(q-.5);
        float grout=1.0-smoothstep(.013,.034,min(d.x,d.y));
        float pattern=floorTile ? .042*cos(6.283*(q.x+q.y))*.5+.037*sin(6.283*(q.x-q.y)) : 0.0;
        if(bathFloor) pattern+=mix(-.14,.13,step(q.x,q.y)*.72+mod(cell.x+cell.y,2.0)*.28);
        if(diningFloor) pattern+=(noise(p*13.8)-.5)*.14;
        float glaze=pow(max(0.0,dot(n,normalize(light+toward))),44.0);
        vec3 glazeBody=finish(q*.79+vec2(hash(cell),hash(cell+.61)),3.0);
        c *= (.55+.065*hash(cell)+pattern+glazeBody*.49)*(.89+.18*diffuse);
        c=mix(c,bathFloor ? vec3(.71,.70,.65) : c*.67,grout*.68);
        c+=vec3(.22,.24,.25)*glaze*(1.0-grout);
      } else if (uMaterial == 29) {
        float shine=pow(max(0.0,dot(n,normalize(light+toward))),62.0);
        c *= .77+.29*diffuse+.07*max(n.y,0.0);
        c += vec3(.20,.22,.24)*shine;
      } else if (uMaterial == 30) {
        c *= 1.13;
      } else if (uMaterial == 31) {
        float streak=sin(vLocal.y*156.0-uTime*32.0)*.5+.5;
        float rim=pow(1.0-abs(dot(n,toward)),2.0);
        c=mix(c,vec3(.94,.98,1.0),.34*streak+.35*rim);
        opacity *= .39+.31*streak+.19*rim;
      } else if (uMaterial == 37 || uMaterial == 38) {
        vec2 p=vUV*2.0-1.0;
        float edge=uMaterial==38
          ? 1.0-smoothstep(.32,1.0,vUV.y+(noise(vP.xz*16.0+vP.y*8.6)-.5)*.32)
          : 1.0-smoothstep(.29,.94,length(p)+(noise(p*4.9+vP.xz*.09)-.5)*.32);
        float grit=noise(vP.xz*45.0+vP.y*41.0);
        opacity *= edge*(.74+.25*grit);
        c=mix(vec3(.017,.014,.011),vec3(.074,.057,.039),grit*.62);
        if(opacity<.012) discard;
      } else {
        float soft = uMaterial == 8 ? 1.0 : 0.0;
        vec3 h = normalize(light+toward);
        float specular = pow(max(0.0,dot(h,n)),48.0) * (.24-.18*soft);
        float sheen = pow(1.0-max(0.0,dot(n,toward)),3.5)*(.074-.050*soft);
        float detail = noise(vLocal.xz*680.0 + vLocal.y*185.0);
        c *= (.97 + detail*.07)*(ambient+diffuse*.36);
        c += vec3(.86,.94,1.0)*(specular+sheen);
      }

      c *= 1.0-fray*.56;
      if (uProp.w >= 4.0) c *= mix(vec3(.16,.14,.12),vec3(.54,.47,.40),noise(vLocal.xz*6.7+vLocal.y*4.2));
      if (uProp.x > 4.5) c *= vec3(.78,.75,.71);
      if (uHand == 0) {
        if(uMaterial!=30) for(int i=0;i<10;i++) {
          if(i>=uRoomCount) break;
          vec3 d=vP-uRoomData[i].xyz;
          vec4 b=uRoomBounds[i];
          if(abs(d.y)>b.y || abs(d.x)>b.x+b.z || abs(d.z)>b.x+b.z) continue;
          float cs=cos(b.w), sn=sin(b.w);
          vec2 at=vec2(cs*d.x-sn*d.z,sn*d.x+cs*d.z);
          if(abs(at.x)>b.x || abs(at.y)>b.z) continue;
          float glow=1.0-smoothstep(.15,1.34,length(at/max(b.xz,vec2(.12))));
          c *= mix(vec3(.53,.56,.60),vec3(1.02,1.0,.965)+.14*glow,uRoomData[i].w);
          break;
        }
        if(uBlastLight.w>.001) {
          vec3 fromFlash=uBlastLight.xyz-vP;
          float distance=length(fromFlash);
          float strength=uBlastLight.w*exp(-distance*.25)*(.33+.67*abs(dot(n,fromFlash/max(distance,.015))));
          c+=vec3(1.28,.69,.25)*strength;
        }
        float distanceToCamera = length(vP-uEye);
        float haze = (1.0-exp(-distanceToCamera*.0032))*.74;
        vec3 air = mix(vec3(.355,.415,.438),vec3(.54,.626,.677),smoothstep(17.0,134.0,vP.y));
        c = mix(c, air, haze);
        float fog = 1.0-exp(-distanceToCamera*.169);
        vec3 pool = mix(vec3(.235,.285,.180),vec3(.35,.397,.245),exp(min(vP.y,0.0)*.91));
        c = mix(c,mix(c*vec3(.59,.78,.56),pool,fog),uSubmerged);
      } else {
        c = mix(c,c*vec3(.67,.85,.64),uSubmerged*.76);
      }
      pixel = vec4(c,opacity);
    }`;

  const rippleGLSL = `
    uniform vec4 uRipples[${waterRipples.limit}];
    uniform highp int uRippleCount;
    float rippleRadius(float age, float power) {
      return ${waterRipples.origin}+age*(${waterRipples.speed}+${waterRipples.boost}*min(power,1.6));
    }
    float rippleFade(float age, float power) {
      return exp(-age*mix(1.40,.66,min(power,1.0)))*(1.0-smoothstep(2.72,${waterRipples.life},age));
    }
    float ripplePacket(float front, float age, float power) {
      float width = mix(.48,1.48,smoothstep(.22,1.18,power)) + age*.11;
      return smoothstep(-width,-width*.32,front)*(1.0-smoothstep(.08,.44,front));
    }`;

  const waterVertex = `#version 300 es
    precision highp float;
    ${meshInputs}
    uniform mat4 uVP;
    uniform float uTime;
    ${rippleGLSL}
    out vec3 vP;
    out float vBed;
    void main() {
      vP = aPosition;
      vBed = aUV.x;
      float wave = sin(vP.x*1.45 + vP.z*3.2 + uTime*1.8)*.023
                 + sin(vP.x*3.1 - vP.z*1.2 - uTime*2.2)*.010;
      for (int i=0; i<uRippleCount; i++) {
        vec4 r = uRipples[i];
        float age = uTime-r.z;
        float radius = rippleRadius(age,r.w);
        vec2 delta = vP.xz-r.xy;
        if (max(abs(delta.x),abs(delta.y)) > radius+.54) continue;
        float front = length(delta)-radius;
        float band = ripplePacket(front,age,r.w);
        if (band > 0.0) wave += .109*r.w*band*rippleFade(age,r.w)*sin(front*5.8);
      }
      vP.y += clamp(wave,-.23,.24);
      gl_Position = uVP * vec4(vP,1);
    }`;

  const waterFragment = `#version 300 es
    precision highp float;
    in vec3 vP;
    in float vBed;
    out vec4 pixel;
    uniform vec3 uEye;
    uniform vec2 uSize;
    uniform sampler2D uReflection;
    uniform mat4 uReflectionVP;
    uniform bool uReusedReflection;
    uniform float uTime;
    uniform float uSubmerged;
    ${rippleGLSL}
    ${hashGLSL}
    void main() {
      vec2 p = vP.xz;
      float t = uTime;
      vec2 drift = vec2(-t*.018,t*.36);
      float warp = noise(p*vec2(.32,.62) + drift*.42)*3.5;
      float eddies = noise(p*vec2(.66,1.09) + drift);
      float broad = sin(dot(p,vec2(.79,3.84)) + t*1.52 + warp);
      float shortWave = sin(dot(p,vec2(-1.31,8.74)) + t*3.36 + broad*.67 + warp*.82+eddies*2.29);
      float catspaw = sin(dot(p,vec2(3.35,15.01)) + t*4.73 + eddies*3.4 + warp);
      vec2 slant = vec2(.027,.086)*broad + vec2(-.027,.059)*shortWave + vec2(.022,.038)*catspaw;
      float ring = 0.0, trough = 0.0, froth = 0.0;
      float footprint = max(length(dFdx(p)),length(dFdy(p)));
      float detail = 1.0-smoothstep(.085,.31,footprint);
      for (int i=0; i<uRippleCount; i++) {
        vec4 r = uRipples[i];
        float age = t-r.z;
        float radius = rippleRadius(age,r.w);
        float foamRadius = .30+.48*r.w+age*.58;
        vec2 delta = p-r.xy;
        if (max(abs(delta.x),abs(delta.y)) > max(radius+.44,foamRadius)) continue;
        float d = length(delta);
        float front = d-radius;
        float packet = ripplePacket(front,age,r.w);
        if (packet > .001) {
          float pulse = packet*r.w*rippleFade(age,r.w);
          float crest = cos((front+.048*broad+.031*shortWave)*mix(21.5,13.0,smoothstep(.25,3.3,age)));
          vec2 outward = delta/max(.06,d);
          float light = clamp(.65+.27*dot(outward,vec2(-.75,-.66))+.13*shortWave,.22,1.0);
          float breaks = mix(.35,1.0,smoothstep(-.54,.80,shortWave*.62+broad*.73));
          slant += outward*pulse*(crest*.15*detail+sin(front*5.8)*.14);
          ring += pulse*(.021+detail*.45*light*breaks*smoothstep(.35,.93,crest));
          trough += pulse*.26*detail*smoothstep(.21,.95,-crest);
        }
        if (age < 1.19 && d < foamRadius) {
          float wake = cos((d-(foamRadius*.34+age*.13))*15.0 + broad*.61);
          float bubbles = smoothstep(.40,1.13,r.w)*(1.0-smoothstep(.24,1.19,age));
          froth = max(froth,bubbles*(.35+.65*smoothstep(-.38,.97,wake))*(1.0-smoothstep(foamRadius*.35,foamRadius,d)));
        }
      }
      slant = clamp(slant,vec2(-.28),vec2(.28));
      vec3 n = normalize(vec3(-slant.x,1.0,-slant.y));
      vec3 v = normalize(uEye-vP);
      if (uSubmerged>.01) {
        float window = smoothstep(.35,.86,dot(-n,v));
        float waves = smoothstep(.31,.86,shortWave*.55+catspaw*.31+broad*.22);
        float range = 1.0-exp(-length(uEye-vP)*.16);
        vec3 glow = mix(vec3(.223,.307,.198),vec3(.72,.757,.600),window*.75);
        glow += vec3(.64,.71,.54)*(waves*.17+min(.32,ring));
        glow = mix(glow,vec3(.278,.328,.205),range*.81);
        pixel = vec4(glow,.91);
        return;
      }
      float grazing = 1.0-max(0.0,dot(v,n));
      float fresnel = .045 + .88*pow(grazing,3.35);
      vec2 uv = gl_FragCoord.xy/uSize;
      if (uReusedReflection) {
        vec4 previous = uReflectionVP*vec4(vP,1.0);
        vec2 projected = previous.xy/max(.001,previous.w)*.5+.5;
        vec2 edge = min(projected,1.0-projected);
        uv = mix(uv,projected,smoothstep(.0,.045,min(edge.x,edge.y))*step(.001,previous.w));
      }
      vec2 bent = clamp(uv + slant * (.098+.067*grazing), vec2(.002), vec2(.998));
      vec3 mirrored = texture(uReflection, bent).rgb;
      float deep = max(0.0,-vBed);
      vec3 body = mix(vec3(.521,.483,.327),vec3(.178,.216,.113),smoothstep(.03,1.42,deep));
      body *= .90+.16*eddies;
      float mirroredLuma = dot(mirrored,vec3(.299,.587,.114));
      mirrored = mix(mirrored,vec3(mirroredLuma),.19)*vec3(.91,.95,.82);
      vec3 color = mix(body,mirrored,clamp(fresnel+.102,0.0,.92));
      vec3 halfLight = normalize(v+normalize(vec3(-.57,.69,-.43)));
      float glint = pow(max(0.0,dot(n,halfLight)),140.0);
      float skyBreak = smoothstep(.42,.87,shortWave*.69+catspaw*.23+broad*.17)*pow(grazing,.52);
      float patchLight = smoothstep(.27,.73,noise(p*vec2(.83,.52)+drift*.26));
      float lip = exp(-abs(vBed + .015)*34.0);
      float shoreFoam = lip * smoothstep(.49,.88,noise(p*8.8+vec2(t*.43,-t*.35))) * (.52+.48*broad);
      float bubbles = 0.0;
      if (froth > .002) {
        bubbles = froth*smoothstep(.30,.75,noise(p*12.3+vec2(t*.72,-t*.53)))*(.66+.34*broad);
      }
      color *= 1.0-min(.27,trough);
      color += vec3(.93,.96,.91)*(glint*.37 + skyBreak*(.075+.25*patchLight) + min(.77,ring) + shoreFoam*.31 + bubbles*.70);
      float alpha = clamp(.10 + (1.0-exp(-deep*1.60))*.56 + fresnel*.40 + min(.60,ring)*.72 + shoreFoam*.29 + bubbles*.37, .10, .98);
      pixel = vec4(color,alpha);
    }`;

  const particleVertex = `#version 300 es
    precision highp float;
    layout(location=0) in vec3 aPosition;
    layout(location=1) in vec4 aColor;
    layout(location=2) in float aSize;
    layout(location=3) in vec4 aDrop;
    uniform mat4 uVP;
    uniform vec2 uSize;
    out vec4 vColor;
    out vec2 vAxis;
    out float vStretch;
    flat out float vDrop;
    void main() {
      gl_Position = uVP * vec4(aPosition,1);
      float depth = max(.09,gl_Position.w);
      float size = aSize*uSize.y/depth;
      vDrop = aDrop.w;
      vAxis = vec2(0.0,1.0);
      vStretch = 1.0;
      gl_PointSize = clamp(size,1.0,38.0);
      if (vDrop > .5 && vDrop < 1.5) {
        vec4 travel = uVP * vec4(aDrop.xyz*.027,0.0);
        vec2 motion = (travel.xy-gl_Position.xy*travel.w/depth)*vec2(uSize.x,-uSize.y)*(.5/depth);
        float distance = length(motion);
        if (distance > .001) vAxis = motion/distance;
        vStretch += min(2.25,distance/max(1.3,size));
        gl_PointSize = clamp(size*vStretch,1.0,47.0);
      }
      vColor = aColor;
      if (vDrop > .5) vColor.a *= smoothstep(.14,.49,depth);
    }`;

  const particleFragment = `#version 300 es
    precision highp float;
    in vec4 vColor;
    in vec2 vAxis;
    in float vStretch;
    flat in float vDrop;
    out vec4 pixel;
    void main() {
      vec2 p = gl_PointCoord*2.0-1.0;
      if (vDrop > 1.5) {
        float veil=max(0.0,1.0-dot(p,p));
        pixel=vec4(vColor.rgb,vColor.a*veil*veil*.72);
        return;
      }
      if (vDrop > .5) {
        vec2 drop = vec2(dot(p,vAxis),dot(p,vec2(-vAxis.y,vAxis.x))*vStretch);
        drop.y /= mix(.73,1.0,smoothstep(-.84,.58,drop.x));
        float edge = length(drop);
        if (edge > 1.0) discard;
        float shine = 1.0-smoothstep(.075,.54,length(drop-vec2(.34,-.29)));
        float rim = smoothstep(.35,.76,edge);
        vec3 color = mix(vColor.rgb*.69,vec3(.99,1.0,.985),.24+.71*shine+.05*rim);
        pixel = vec4(color,vColor.a*(.42+.44*shine+.14*rim)*(1.0-smoothstep(.65,1.0,edge)));
        return;
      }
      float d = length(p);
      if (d > 1.0) discard;
      pixel = vec4(vColor.rgb, vColor.a*(1.0-smoothstep(.25,1.0,d)));
    }`;

  const plumeVertex = `#version 300 es
    precision highp float;
    layout(location=0) in vec3 aCenter;
    layout(location=1) in vec2 aSizeAlpha;
    layout(location=2) in vec4 aCloud;
    uniform mat4 uVP;
    uniform mat3 uAxes;
    out vec2 vCorner;
    flat out vec4 vCloud;
    flat out float vAlpha;
    void main() {
      vec2 p=vec2(float(gl_VertexID%2),float(gl_VertexID/2))*2.0-1.0;
      float stretch=aCloud.z>3.5 ? 2.38 : aCloud.z>2.5 ? mix(1.30,1.82,aCloud.y) : 1.0;
      vec3 corner=uAxes[0]*p.x+uAxes[1]*p.y*stretch;
      gl_Position=uVP*vec4(aCenter+corner*aSizeAlpha.x,1.0);
      vCorner=p;
      vCloud=aCloud;
      vAlpha=aSizeAlpha.y;
    }`;

  const plumeFragment = `#version 300 es
    precision highp float;
    in vec2 vCorner;
    flat in vec4 vCloud;
    flat in float vAlpha;
    out vec4 pixel;
    ${hashGLSL}
    void main() {
      float seed=vCloud.x, age=vCloud.y, kind=vCloud.z;
      if(kind>3.5) {
        float point=length(vCorner*vec2(1.12,1.0));
        float core=1.0-smoothstep(.12,.86,point);
        pixel=vec4(mix(vec3(.99,.24,.016),vec3(1.6,1.15,.58),core),vAlpha*core);
        return;
      }
      if(kind>2.5) {
        float y=vCorner.y*.5+.5;
        float curl=sin(y*7.3+age*7.8+seed*6.28)*.29*y;
        vec2 q=vec2(vCorner.x-curl,vCorner.y+age*.67);
        float turbulence=noise(q*vec2(3.9,4.7)+seed*19.0);
        float tongue=noise(q*vec2(7.1,8.5)-vec2(seed*15.3,age*1.9));
        float tip=.81+.16*turbulence;
        float width=mix(.83,.09,pow(y,.79))*(.64+.55*turbulence);
        float edge=abs(q.x)+(.48-tongue)*(.13+y*.21);
        float mask=(1.0-smoothstep(width*.50,width,edge))*smoothstep(.02,.20,y)*(1.0-smoothstep(tip-.15,tip,y));
        float heat=(1.0-smoothstep(width*.06,width*.74,edge))*(1.0-smoothstep(.30,.82,y));
        vec3 rim=mix(vec3(.55,.052,.009),vec3(1.30,.40,.049),turbulence);
        vec3 core=mix(vec3(1.43,.62,.078),vec3(1.58,1.39,.78),smoothstep(.35,.83,heat));
        pixel=vec4(mix(rim,core,smoothstep(.13,.72,heat)),clamp(vAlpha*mask*(.89+.20*tongue),0.0,1.0));
        return;
      }
      float cs=cos(vCloud.w),sn=sin(vCloud.w);
      vec2 p=mat2(cs,sn,-sn,cs)*vCorner;
      vec2 q=p+vec2(seed*19.0,age*.57);
      vec2 curl=vec2(noise(q*2.6+vec2(7.1,age)),noise(q*2.9-vec2(age,5.7)))-.5;
      q+=curl*.53;
      float billow=.56*noise(q*3.64)+.30*noise(q*8.73)+.14*noise(q*20.3);
      float rim=length(vCorner)+(.49-billow)*.88;
      float boundary=1.0-smoothstep(.85,1.0,max(abs(p.x),abs(p.y)));
      float alpha=vAlpha*(1.0-smoothstep(.18,.97,rim))*(.46+.54*billow)*boundary;
      vec3 c;
      if(kind<.5) {
        float core=(1.0-smoothstep(.08,1.0,rim))*mix(.46,1.1,billow);
        vec3 yellow=mix(vec3(1.34,.49,.08),vec3(1.55,1.37,.85),smoothstep(.28,.74,core-age*.37));
        c=mix(vec3(.62,.14,.035),yellow,smoothstep(.17,.65,billow+core-age*.24));
        alpha*=1.0+.47*core;
      } else {
        vec3 shadow=kind<1.5 ? vec3(.085,.087,.085) : vec3(.37,.306,.24);
        vec3 light=kind<1.5 ? vec3(.50,.50,.46) : vec3(.71,.62,.50);
        c=mix(shadow,light,clamp(billow*.81+.15*vCorner.y+.20*seed,0.0,1.0));
        if(kind<1.5) c+=vec3(.26,.08,.015)*(1.0-smoothstep(0.0,.28,age))*(1.0-billow);
      }
      pixel=vec4(c,clamp(alpha,0.0,1.0));
    }`;

  const filmFragment = () => `#version 300 es
    precision highp float;
    in vec2 uv;
    out vec4 pixel;
    uniform sampler2D uScene;
    uniform vec2 uSize;
    uniform float uTime;
    uniform float uBlastExposure;
    uniform sampler2D uSunMask;
    uniform vec4 uSunlight;
    uniform float uFlareStrength;
    ${Valley.sunlight.flareGLSL}
    ${hashGLSL}
    void main() {
      float frame = floor(uTime*29.97);
      vec2 tape = min(uSize,vec2(650.0,436.0));
      float line = floor(uv.y*tape.y);
      float jog = (hash(vec2(floor(line*.48),frame))-.5)*.40/tape.x;
      float track = smoothstep(.999,1.0,hash(vec2(floor(line*.31),floor(frame*.15))));
      vec2 p = uv + vec2(jog+track*.0025,0);
      vec2 dx = vec2(1.0/tape.x,0), dy = vec2(0,.83/tape.y);
      vec3 middle = texture(uScene,p).rgb;
      vec3 left = texture(uScene,p-dx*1.24).rgb, right = texture(uScene,p+dx*1.24).rgb;
      vec3 vertical = (texture(uScene,p+dy).rgb+texture(uScene,p-dy).rgb)*.5;
      vec3 signal = middle*.61+(left+right)*.147+vertical*.096;
      vec3 colors = signal*.44+texture(uScene,p-dx*2.7+dy*.28).rgb*.32
        +texture(uScene,p+dx*2.05).rgb*.24;
      const vec3 weights = vec3(.299,.587,.114);
      float luma = dot(signal,weights);
      float contrast = mix(luma,smoothstep(.038,.929,luma),.39);
      vec3 c = vec3(contrast)+(colors-dot(colors,weights))*.91;
      float nearbyLight = dot(vertical*.60+(left+right)*.20,weights);
      c += vec3(.118,.105,.082)*max(nearbyLight-luma,0.0)*smoothstep(.69,.98,nearbyLight);
      c.r += (right.r-left.r)*.073;
      c.b -= (right.b-left.b)*.077;
      c *= mix(vec3(.979,1.012,.982),vec3(1.021,1.014,.995),smoothstep(.22,.60,luma));
      float fine = hash(vec2(floor(uv.x*tape.x),line)+vec2(frame*7.17,frame*.37))-.5;
      float chroma = hash(vec2(floor(uv.x*tape.x*.44),floor(line*.5))+frame*.63)-.5;
      float raster = (mod(line+mod(frame,2.0),2.0)-.5)*.007;
      float vignette = 1.0-.102*pow(length((uv-.5)*vec2(1.20,1.09)),1.7);
      c += fine*mix(.026,.012,luma)+chroma*vec3(.008,-.004,.010)+raster;
      if(uSunlight.z>.001 && uFlareStrength>0.0){
        vec2 sun=uSunlight.xy,tap=vec2(.003,.003*uSunlight.w);
        float visible=texture(uSunMask,sun).g*.4;
        for(int i=0;i<4;i++){
          float angle=float(i)*1.5707963;
          visible+=texture(uSunMask,sun+vec2(cos(angle),sin(angle))*tap).g*.1;
          visible+=texture(uSunMask,sun+vec2(cos(angle+.785398),sin(angle+.785398))*tap*1.4).g*.05;
        }
        float edge=smoothstep(-.02,.03,sun.x)*smoothstep(-.02,.03,1.0-sun.x)*smoothstep(-.02,.03,sun.y)*smoothstep(-.02,.03,1.0-sun.y);
        c+=lensFlare(uv,sun,uSunlight.w,visible*edge*uSunlight.z*uFlareStrength);
      }
      c=mix(c,vec3(1.0,.928,.79),uBlastExposure*.73);
      pixel = vec4(clamp(c*vignette,0.0,1.0),1);
    }`;

  function program(gl, vertex, fragment) {
    const link = gl.createProgram();
    for (const [type, source] of [[gl.VERTEX_SHADER, vertex], [gl.FRAGMENT_SHADER, fragment]]) {
      const shader = gl.createShader(type);
      gl.shaderSource(shader, source);
      gl.compileShader(shader);
      if (!gl.getShaderParameter(shader, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(shader));
      gl.attachShader(link, shader);
      gl.deleteShader(shader);
    }
    gl.linkProgram(link);
    if (!gl.getProgramParameter(link, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(link));
    const uniforms = {};
    for (let i = 0; i < gl.getProgramParameter(link, gl.ACTIVE_UNIFORMS); i++) {
      const { name } = gl.getActiveUniform(link, i);
      uniforms[name.replace("[0]", "")] = gl.getUniformLocation(link, name);
    }
    return { link, uniforms };
  }

  const loadImage = source => new Promise((resolve, reject) => {
    const image = new Image();
    image.onload = () => resolve(image);
    image.onerror = () => reject(new Error("Unable to load the valley textures."));
    image.src = source;
  });

  class Renderer {
    constructor(canvas) {
      const gl = canvas.getContext("webgl2", { antialias: false, alpha: false, powerPreference: "high-performance" });
      if (!gl) throw new Error("WebGL 2 is unavailable.");
      this.gl = gl;
      this.canvas = canvas;
      this.programs = {
        sky: program(gl, screenVertex, skyFragment),
        mesh: program(gl, meshVertex(), meshFragment()),
        canopy: program(gl, meshVertex(true), meshFragment(true)),
        forest: program(gl,meshVertex(false,false,true),meshFragment(false)),
        water: program(gl, waterVertex, waterFragment),
        particles: program(gl, particleVertex, particleFragment),
        plume: program(gl, plumeVertex, plumeFragment),
        film: program(gl, screenVertex, filmFragment()),
        sunMask: program(gl,screenVertex,Valley.sunlight.maskFragment),
        sunResolve: program(gl,screenVertex,Valley.sunlight.resolveFragment)
      };
      this.fullscreen = gl.createVertexArray();
      this.particleVAO = gl.createVertexArray();
      this.particleBuffer = gl.createBuffer();
      gl.bindVertexArray(this.particleVAO);
      gl.bindBuffer(gl.ARRAY_BUFFER, this.particleBuffer);
      for (const [index, size, offset] of [[0,3,0],[1,4,3],[2,1,7],[3,4,8]]) {
        gl.enableVertexAttribArray(index);
        gl.vertexAttribPointer(index, size, gl.FLOAT, false, 48, offset*4);
      }
      this.plumeVAO=gl.createVertexArray();
      this.plumeBuffer=gl.createBuffer();
      gl.bindVertexArray(this.plumeVAO);
      gl.bindBuffer(gl.ARRAY_BUFFER,this.plumeBuffer);
      for(const [index,size,offset] of [[0,3,0],[1,2,3],[2,4,5]]) {
        gl.enableVertexAttribArray(index);
        gl.vertexAttribPointer(index,size,gl.FLOAT,false,36,offset*4);
        gl.vertexAttribDivisor(index,1);
      }
      this.flip = new Float32Array(identity);
      this.flip[5] = -1;
      this.quality = 1;
      this.sunlight={enabled:true,shafts:1,flare:1};
      this.sunProjection={uv:[.5,.5],fade:0};
      this.cullPlanes=new Float32Array(24);
      this.visibleWater=[];
      this.visibleCanopy=[];
      this.tileRipples=new Float32Array(waterRipples.limit*4);
      this.rippleReach=new Float32Array(waterRipples.limit);
      gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
    }

    use(name) {
      const { gl } = this;
      const p = this.programs[name];
      gl.useProgram(p.link);
      return p.uniforms;
    }

    mesh(builder, material = 0, color = whiteMesh, damageUV = null, skin = null) {
      const { gl } = this;
      const vertexCount=builder.vertices.length/11;
      if(skin && (skin.count<1 || skin.count>maxSkinJoints ||
        skin.joints.length!==vertexCount*4 || skin.weights.length!==vertexCount*4)) {
        throw new Error("Invalid skinned vertex data or joint count.");
      }
      const vao = gl.createVertexArray();
      gl.bindVertexArray(vao);
      gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer());
      gl.bufferData(gl.ARRAY_BUFFER, builder.vertices instanceof Float32Array?builder.vertices:new Float32Array(builder.vertices), gl.STATIC_DRAW);
      gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, gl.createBuffer());
      gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, builder.indices instanceof Uint32Array?builder.indices:new Uint32Array(builder.indices), gl.STATIC_DRAW);
      for (const [index, size, offset] of [[0,3,0],[1,3,3],[2,2,6],[3,3,8]]) {
        gl.enableVertexAttribArray(index);
        gl.vertexAttribPointer(index, size, gl.FLOAT, false, 44, offset*4);
      }
      if(damageUV) {
        gl.bindBuffer(gl.ARRAY_BUFFER,gl.createBuffer());
        gl.bufferData(gl.ARRAY_BUFFER,damageUV,gl.STATIC_DRAW);
        gl.enableVertexAttribArray(5);
        gl.vertexAttribPointer(5,2,gl.FLOAT,false,0,0);
      }
      if(skin) {
        gl.bindBuffer(gl.ARRAY_BUFFER,gl.createBuffer());
        gl.bufferData(gl.ARRAY_BUFFER,new Uint16Array(skin.joints),gl.STATIC_DRAW);
        gl.enableVertexAttribArray(6);
        gl.vertexAttribIPointer(6,4,gl.UNSIGNED_SHORT,0,0);
        gl.bindBuffer(gl.ARRAY_BUFFER,gl.createBuffer());
        gl.bufferData(gl.ARRAY_BUFFER,new Float32Array(skin.weights),gl.STATIC_DRAW);
        gl.enableVertexAttribArray(7);
        gl.vertexAttribPointer(7,4,gl.FLOAT,false,0,0);
      }
      const min=[Infinity,Infinity,Infinity],max=[-Infinity,-Infinity,-Infinity];
      for(let i=0;i<builder.vertices.length;i+=11) for(let axis=0;axis<3;axis++) {
        min[axis]=Math.min(min[axis],builder.vertices[i+axis]);
        max[axis]=Math.max(max[axis],builder.vertices[i+axis]);
      }
      const center=min.map((value,axis)=>(value+max[axis])*.5);
      const radius=Math.hypot(...max.map((value,axis)=>(value-min[axis])*.5));
      const margin=material===5 ? .26 : material===4 ? .09 : 0;
      const bounds=builder.vertices.length ? {min:min.map(value=>value-margin),max:max.map(value=>value+margin)} : null;
      return {vao,count:builder.indices.length,material,color,bounds,joints:skin?.count??0,
        sphere:bounds ? {center,radius:radius+margin} : null};
    }

    texture(image, repeat) {
      const { gl } = this;
      const tex = gl.createTexture();
      gl.bindTexture(gl.TEXTURE_2D, tex);
      gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL, true);
      gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, image);
      gl.generateMipmap(gl.TEXTURE_2D);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, repeat ? gl.MIRRORED_REPEAT : gl.CLAMP_TO_EDGE);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, repeat ? gl.MIRRORED_REPEAT : gl.CLAMP_TO_EDGE);
      const anisotropy = gl.getExtension("EXT_texture_filter_anisotropic");
      if (anisotropy) gl.texParameterf(gl.TEXTURE_2D, anisotropy.TEXTURE_MAX_ANISOTROPY_EXT, 4);
      return tex;
    }

    async loadTextures(sources) {
      const [atlas, leaf, surfaces, finishes] = await Promise.all([
        loadImage(sources.location||sources.materials),loadImage(sources.foliage),loadImage(sources.camcorder),
        loadImage(sources.finishes||sources.materials)
      ]);
      const tile = document.createElement("canvas");
      const context = tile.getContext("2d");
      tile.width = tile.height = 512;
      const tiles = image => [[0,0],[1,0],[0,1],[1,1]].map(([x,y]) => {
        const half = Math.floor(image.width/2);
        context.drawImage(image,x*half+3,y*half+3,half-6,half-6,0,0,512,512);
        return this.texture(tile, true);
      });
      this.textures = tiles(atlas);
      this.surfaceTextures = tiles(surfaces);
      tile.width = 1024; tile.height = 512;
      context.drawImage(leaf, 0, 0, tile.width, tile.height);
      this.textures.push(this.texture(tile, false));

      const {gl}=this, half=Math.floor(finishes.width/2);
      const target=gl.TEXTURE_2D_ARRAY;
      tile.width=tile.height=half;
      this.finishTextures=gl.createTexture();
      gl.bindTexture(target,this.finishTextures);
      gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL,false);
      gl.texStorage3D(target,1+Math.floor(Math.log2(half)),gl.RGBA8,half,half,4);
      for(let layer=0;layer<4;layer++) {
        const x=(layer%2)*half, y=Math.floor(layer/2)*half;
        context.drawImage(finishes,x,y,half,half,0,0,half,half);
        const rgba=context.getImageData(0,0,half,half).data;
        gl.texSubImage3D(target,0,0,0,layer,half,half,1,gl.RGBA,gl.UNSIGNED_BYTE,new Uint8Array(rgba.buffer));
      }
      gl.generateMipmap(target);
      gl.texParameteri(target,gl.TEXTURE_MIN_FILTER,gl.LINEAR_MIPMAP_LINEAR);
      gl.texParameteri(target,gl.TEXTURE_MAG_FILTER,gl.LINEAR);
      gl.texParameteri(target,gl.TEXTURE_WRAP_S,gl.MIRRORED_REPEAT);
      gl.texParameteri(target,gl.TEXTURE_WRAP_T,gl.MIRRORED_REPEAT);
      if(globalThis.NajinFace21) await Valley.face21.loadAssets(this);
      if(Valley.starexSurface23) await Valley.starexSurface23.load(this);
    }

    target(w, h, old) {
      const { gl } = this;
      if (old) {
        gl.deleteTexture(old.texture);
        gl.deleteTexture(old.depth);
        gl.deleteFramebuffer(old.framebuffer);
      }
      const framebuffer = gl.createFramebuffer(), texture = gl.createTexture(), depth = gl.createTexture();
      gl.bindFramebuffer(gl.FRAMEBUFFER, framebuffer);
      gl.bindTexture(gl.TEXTURE_2D, texture);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
      gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA8,w,h,0,gl.RGBA,gl.UNSIGNED_BYTE,null);
      gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT0,gl.TEXTURE_2D,texture,0);
      gl.bindTexture(gl.TEXTURE_2D,depth);
      gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.NEAREST);
      gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.NEAREST);
      gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);
      gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
      gl.texImage2D(gl.TEXTURE_2D,0,gl.DEPTH_COMPONENT24,w,h,0,gl.DEPTH_COMPONENT,gl.UNSIGNED_INT,null);
      gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.DEPTH_ATTACHMENT,gl.TEXTURE_2D,depth,0);
      if (gl.checkFramebufferStatus(gl.FRAMEBUFFER) !== gl.FRAMEBUFFER_COMPLETE) throw new Error("Unable to create the game framebuffer.");
      return { framebuffer, texture, depth, w, h };
    }

    resize() {
      const { canvas } = this;
      const w = canvas.clientWidth || 900, h = canvas.clientHeight || 600;
      const scale = Math.min(1, 1008/w, 672/h) * this.quality;
      const cw = Math.max(2, Math.round(w*scale)), ch = Math.max(2, Math.round(h*scale));
      if (!this.surface || canvas.width !== cw || canvas.height !== ch) {
        canvas.width = cw; canvas.height = ch;
        this.surface = this.target(cw, ch, this.surface);
        this.litSurface=this.target(cw,ch,this.litSurface);
        this.sunMask=this.target(Math.max(2,Math.round(cw/4)),Math.max(2,Math.round(ch/4)),this.sunMask);
        this.reflection = this.target(Math.max(2, Math.round(cw*.48)), Math.max(2, Math.round(ch*.48)), this.reflection);
      }
      return cw / ch;
    }

    bindTexture(unit, tex) {
      const { gl } = this;
      gl.activeTexture(gl.TEXTURE0 + unit);
      gl.bindTexture(gl.TEXTURE_2D, tex);
    }

    clothMask(mask) {
      const {gl}=this, first=!mask.texture;
      if(first) mask.texture=gl.createTexture();
      this.bindTexture(11,mask.texture);
      if(!first && !mask.dirty) return;
      gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL,false);
      if(first) {
        gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.NEAREST);
        gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.NEAREST);
        gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);
        gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
        gl.texImage2D(gl.TEXTURE_2D,0,gl.R8,mask.width,mask.height,0,gl.RED,gl.UNSIGNED_BYTE,mask.pixels);
      } else gl.texSubImage2D(gl.TEXTURE_2D,0,0,0,mask.width,mask.height,gl.RED,gl.UNSIGNED_BYTE,mask.pixels);
      mask.dirty=false;
    }

    sky(target, camera, time, reflected, submerged = 0) {
      const { gl } = this;
      gl.bindFramebuffer(gl.FRAMEBUFFER, target.framebuffer);
      gl.viewport(0, 0, target.w, target.h);
      gl.disable(gl.DEPTH_TEST);
      gl.disable(gl.BLEND);
      gl.depthMask(true);
      gl.clear(gl.DEPTH_BUFFER_BIT);
      const u = this.use("sky");
      gl.uniformMatrix3fv(u.uAxes, false, camera.axes);
      gl.uniform2fv(u.uFrustum, camera.frustum);
      gl.uniform1f(u.uTime, time);
      gl.uniform1f(u.uMirror, reflected ? -1 : 1);
      gl.uniform1f(u.uSubmerged, submerged);
      gl.bindVertexArray(this.fullscreen);
      gl.drawArrays(gl.TRIANGLES, 0, 3);
      gl.enable(gl.DEPTH_TEST);
    }

    meshViewUniforms(u) {
      const { gl } = this;
      const {vp,at,time,reflected,submerged,roomLights}=this.meshView;
      gl.uniformMatrix4fv(u.uVP, false, vp);
      gl.uniform3fv(u.uEye, at);
      gl.uniform1f(u.uTime, time);
      gl.uniform1i(u.uReflect, +reflected);
      gl.uniform4fv(u.uBlastLight,this.blastLight);
      gl.uniform1f(u.uSubmerged, submerged);
      gl.uniform1i(u.uRoomCount,roomLights?.count??0);
      if(roomLights?.count) {
        gl.uniform4fv(u.uRoomData,roomLights.data);
        gl.uniform4fv(u.uRoomBounds,roomLights.bounds);
      }
    }

    beginMeshes(vp, at, time, reflected = false, held = false, submerged = 0, roomLights = null) {
      const { gl } = this;
      this.heldPass=held;
      this.meshView={vp,at,time,reflected,submerged,roomLights};
      if(!held) setFrustum(this.cullPlanes,vp);
      this.bindMeshView(this.use("mesh"),held);
    }

    bindMeshView(u,held=false) {
      const {gl}=this;
      this.meshViewUniforms(u);
      gl.uniform1i(u.uHand, +held);
      gl.uniform1i(u.uHairContact,0);
      gl.uniform1f(u.uCharacterShade,window.ZulyOriginalCharacterShade?0:1);
      for (const [i, name] of [[0,"uSand"],[1,"uStone"],[2,"uLeafLitter"],[3,"uBark"],[4,"uLeaves"]]) {
        this.bindTexture(i, this.textures[i]);
        gl.uniform1i(u[name], i);
      }
      for (const [i,name] of ["uFabric","uVinyl","uSkin","uPlastic"].entries()) {
        this.bindTexture(7+i,this.surfaceTextures[i]);
        gl.uniform1i(u[name],7+i);
      }
      this.bindTexture(11,this.surfaceTextures[0]);
      gl.uniform1i(u.uClothMask,11);
      this.bindTexture(12,this.roadLabels || this.textures[0]);
      gl.uniform1i(u.uRoadLabels,12);
      this.bindTexture(13,this.securityFeed?.texture || this.textures[0]);
      gl.uniform1i(u.uCctv,13);
      this.bindTexture(14,this.lobbyPrint || this.textures[0]);
      gl.uniform1i(u.uLobbyPrint,14);
      gl.activeTexture(gl.TEXTURE0+15);
      gl.bindTexture(gl.TEXTURE_2D_ARRAY,this.finishTextures);
      gl.uniform1i(u.uFinishes,15);
    }

    draw(mesh, matrix = identity, belt = 0, effect = null, u = this.programs.mesh.uniforms) {
      if(!this.heldPass && mesh.sphere && !effect?.sleeve && !mesh.joints) {
        const {center,radius}=mesh.sphere;
        const x=matrix[12]+matrix[0]*center[0]+matrix[4]*center[1]+matrix[8]*center[2];
        const y=matrix[13]+matrix[1]*center[0]+matrix[5]*center[1]+matrix[9]*center[2];
        const z=matrix[14]+matrix[2]*center[0]+matrix[6]*center[1]+matrix[10]*center[2];
        const scale=Math.max(Math.hypot(matrix[0],matrix[1],matrix[2]),Math.hypot(matrix[4],matrix[5],matrix[6]),
          Math.hypot(matrix[8],matrix[9],matrix[10]));
        const extent=(radius+(effect?.kind ? .96 : 0))*scale, planes=this.cullPlanes;
        for(let i=0;i<planes.length;i+=4) {
          if(planes[i]*x+planes[i+1]*y+planes[i+2]*z+planes[i+3]<-extent) return;
        }
      }
      const { gl } = this;
      const starex23=mesh.material>=58&&mesh.material<=61&&this.starex23;
      if(starex23){gl.uniform1i(u.uFaceBase21,14);gl.uniform1i(u.uFaceOverlay21,13);this.bindTexture(14,starex23.base);this.bindTexture(12,starex23.normal);this.bindTexture(13,starex23.rm);this.bindTexture(11,starex23.cabin);}
      const face21=effect?.face21;
      gl.uniform1f(u.uFace21,face21 ? (face21.debug??(face21.hair?3:face21.raw?2:1)) : 0);
      if(face21){
        this.bindTexture(14,face21.base);this.bindTexture(13,face21.overlay);this.bindTexture(12,face21.normal);
        gl.uniform1i(u.uFaceBase21,14);gl.uniform1i(u.uFaceOverlay21,13);
        gl.uniform4fv(u.uFaceMap21,face21.map);gl.uniform1f(u.uFaceGate21,face21.gate);
      }
      const eye15=effect?.eyeSurface15;gl.uniform4f(u.uEyeSurface15,eye15?1:0,eye15?.blink??0,eye15?.gaze?.[0]??0,eye15?.gaze?.[1]??0);gl.uniform4f(u.uEyeMetric15,...(eye15?.metric??[1,1,.5,.5]));
      const face=effect?.faceMorph;gl.uniform3f(u.uEyeMorph,face?.blink??0,face?.gaze?.[0]??0,face?.gaze?.[1]??0);
      gl.uniformMatrix4fv(u.uModel, false, matrix);
      const hair=effect?.hairContact;gl.uniform1i(u.uHairContact,hair?1:0);if(hair){gl.uniform1f(u.uHairFloor,hair.floor);gl.uniform4fv(u.uHairSpheres,hair.spheres);}
      gl.uniform1i(u.uMaterial, mesh.material);
      if(mesh.material===33) gl.uniform1i(u.uCctvChannel,this.securityFeed?.monitor===effect?.monitor ? this.securityFeed?.channel??0 : 0);
      if(effect?.sleeve) {
        gl.uniform3fv(u.uSleeve,effect.sleeve);
        gl.uniform1i(u.uArmIK,Number(effect.ik??false));
      }
      const state=effect?.state;
      const mask=state?.mask;
      const flags=(mask ? 2 : Number(Boolean(state)))+(effect?.charred ? 4 : 0);
      gl.uniform4f(u.uProp,effect?.kind??0,effect?.phase??0,effect?.air??1,flags);
      if(effect?.tube) gl.uniform4fv(u.uTubeShape,effect.tube);
      if(state) {
        gl.uniform4fv(u.uDentAnchors,state.anchors);
        gl.uniform4fv(u.uDentPressure,state.pressure);
        if(mask) this.clothMask(mask);
        else gl.uniform4fv(u.uHoles,state.holes);
      }
      if (mesh.material === 9) gl.uniform1f(u.uBelt,belt);
      gl.uniform4fv(u.uColor, mesh.color);
      gl.bindVertexArray(mesh.vao);
      const deformation=effect?.deformation;
      if(deformation) {
        deformation.buffer??=gl.createBuffer();
        gl.bindBuffer(gl.ARRAY_BUFFER,deformation.buffer);
        if(deformation.dirty) {
          gl.bufferData(gl.ARRAY_BUFFER,deformation.offsets,gl.DYNAMIC_DRAW);
          deformation.dirty=false;
        }
        gl.enableVertexAttribArray(4);
        gl.vertexAttribPointer(4,3,gl.FLOAT,false,0,0);
      }
      gl.drawElements(gl.TRIANGLES, mesh.count, gl.UNSIGNED_INT, 0);
      if(deformation) gl.disableVertexAttribArray(4);
      if(face21||starex23){this.bindTexture(11,this.surfaceTextures[0]);this.bindTexture(12,this.roadLabels||this.textures[0]);this.bindTexture(13,this.securityFeed?.texture||this.textures[0]);this.bindTexture(14,this.lobbyPrint||this.textures[0]);}
    }

    drawOpaqueBatch05(parts) {
      if(window.ZulyOriginalDrawSubmit05){for(const p of parts)this.draw(p.mesh,p.matrix,p.belt,p.effect);return;}
      const groups=new Map(),single=[],planes=this.cullPlanes;
      for(const p of parts){
        const {mesh,effect,palette}=p,m=p.matrix??identity;
        if(effect||palette||mesh.joints||mesh.material===9||mesh.material===33||(mesh.material>=58&&mesh.material<=61)){single.push(p);continue;}
        if(!this.heldPass&&mesh.sphere){
          const c=mesh.sphere.center,x=m[12]+m[0]*c[0]+m[4]*c[1]+m[8]*c[2],y=m[13]+m[1]*c[0]+m[5]*c[1]+m[9]*c[2],z=m[14]+m[2]*c[0]+m[6]*c[1]+m[10]*c[2];
          const e=mesh.sphere.radius*Math.max(Math.hypot(m[0],m[1],m[2]),Math.hypot(m[4],m[5],m[6]),Math.hypot(m[8],m[9],m[10]));
          let visible=true;for(let i=0;i<planes.length;i+=4)if(planes[i]*x+planes[i+1]*y+planes[i+2]*z+planes[i+3]<-e){visible=false;break;}if(!visible)continue;
        }
        let group=groups.get(mesh);if(!group)groups.set(mesh,group=[]);group.push(m);
      }
      const {gl}=this;let instanced=false;this.opaqueBatch05Stats??={instances:0,savedCalls:0};
      for(const [mesh,matrices]of groups){
        if(matrices.length<2){single.push({mesh,matrix:matrices[0]});continue;}
        if(!instanced){this.bindMeshView(this.use("forest"),this.heldPass);instanced=true;}
        const u=this.programs.forest.uniforms;
        let q=mesh.opaqueInstances05;if(!q)mesh.opaqueInstances05=q={buffer:gl.createBuffer(),capacity:0,data:null};
        if(q.capacity<matrices.length){q.capacity=Math.max(16,matrices.length*2);q.data=new Float32Array(q.capacity*16);}
        matrices.forEach((m,i)=>q.data.set(m,i*16));
        gl.bindVertexArray(mesh.vao);gl.bindBuffer(gl.ARRAY_BUFFER,q.buffer);gl.bufferData(gl.ARRAY_BUFFER,q.data.subarray(0,matrices.length*16),gl.DYNAMIC_DRAW);
        for(let j=0;j<4;j++){gl.enableVertexAttribArray(8+j);gl.vertexAttribPointer(8+j,4,gl.FLOAT,false,64,j*16);gl.vertexAttribDivisor(8+j,1);}
        gl.uniform4f(u.uProp,0,0,1,0);gl.uniform1i(u.uMaterial,mesh.material);gl.uniform4fv(u.uColor,mesh.color);
        gl.drawElementsInstanced(gl.TRIANGLES,mesh.count,gl.UNSIGNED_INT,0,matrices.length);
        for(let j=0;j<4;j++){gl.disableVertexAttribArray(8+j);gl.vertexAttribDivisor(8+j,0);}
        this.opaqueBatch05Stats.instances+=matrices.length;this.opaqueBatch05Stats.savedCalls+=matrices.length-1;
      }
      if(instanced)this.bindMeshView(this.use("mesh"),this.heldPass);
      for(const p of single)this.draw(p.mesh,p.matrix,p.belt,p.effect);
    }

    drawParts(parts) {
      if(!parts?.length) return;
      const {gl}=this;
      let skinned=false, lastPalette,lastDual15;
      for(const {mesh,matrix,belt,effect,palette} of parts) {
        if(!mesh.joints) {
          if(skinned) this.use("mesh");
          skinned=false;
          this.draw(mesh,matrix,belt,effect);
          continue;
        }
        if(palette?.length!==mesh.joints*16) throw new Error("The joint palette does not match the mesh.");
        if(!this.programs.skinned) {
          const shader=this.programs.skinned=program(gl,meshVertex(false,true),meshFragment());
          this.skinBuffer=gl.createBuffer();
          gl.bindBuffer(gl.UNIFORM_BUFFER,this.skinBuffer);
          gl.bufferData(gl.UNIFORM_BUFFER,maxSkinJoints*64,gl.DYNAMIC_DRAW);
          gl.uniformBlockBinding(shader.link,gl.getUniformBlockIndex(shader.link,"JointPalette"),0);
        }
        if(!skinned) {
          this.bindMeshView(this.use("skinned"),this.heldPass);
          gl.bindBufferBase(gl.UNIFORM_BUFFER,0,this.skinBuffer);
          skinned=true;
        }
        const dual15=mesh.skinning15==="dualQuaternion"&&!!Valley.skinning15;
        gl.uniform1i(this.programs.skinned.uniforms.uDualSkin15,Number(dual15));
        if(palette!==lastPalette||dual15!==lastDual15) {
          gl.bindBuffer(gl.UNIFORM_BUFFER,this.skinBuffer);
          gl.bufferSubData(gl.UNIFORM_BUFFER,0,dual15?Valley.skinning15.pack(palette):palette);
          lastPalette=palette;lastDual15=dual15;
        }
        this.draw(mesh,matrix,belt,effect,this.programs.skinned.uniforms);
      }
      if(skinned) this.use("mesh");
    }

    // Static landscape/forest programs specialize the existing equations, without changing assets.
    staticMaterial06(material,instanced=false) {
      const name=(instanced?"forest06_":"land06_")+material;
      if(!this.programs[name]){
        const specialize=source=>source
          .replace("uniform highp int uMaterial;","const highp int uMaterial = "+material+";")
          .replace("uniform vec4 uProp;","const vec4 uProp = vec4(0.0,0.0,1.0,0.0);")
          .replace("uniform int uHand;","const int uHand = 0;");
        let vertex=specialize(meshVertex(false,false,instanced));
        if(!instanced)vertex=vertex.replace("uniform mat4 uModel;","const mat4 uModel = mat4(1.0);");
        this.programs[name]=program(this.gl,vertex,specialize(meshFragment()));
      }
      return this.use(name);
    }

    drawLandscape(meshes) {
      const {gl,visibleCanopy}=this;visibleCanopy.length=0;
      const opaque=!meshes.some(m=>[6,24,32,41,48,53].includes(m.material));
      const specialized=opaque&&!window.ZulyUniversalShaders06;
      let list=meshes;
      if(specialized){
        list=this.__landVisible06??= [];
        list.length=0;
        const eye=this.meshView.at;
        for(const m of meshes)if(visibleBounds(m.bounds,this.cullPlanes)){
          const b=m.bounds,dx=Math.max(0,b.min[0]-eye[0],eye[0]-b.max[0]),dy=Math.max(0,b.min[1]-eye[1],eye[1]-b.max[1]),dz=Math.max(0,b.min[2]-eye[2],eye[2]-b.max[2]);
          m.__depth06=dx*dx+dy*dy+dz*dz;list.push(m);
        }
        // Nearby opaque geometry writes depth before hidden terrain and buildings.
        list.sort((a,b)=>a.__depth06-b.__depth06);
      }
      let lastMaterial,lastColor,u;
      if(!specialized){u=this.use("mesh");gl.uniformMatrix4fv(u.uModel,false,identity);gl.uniform4f(u.uProp,0,0,1,0);}
      for(const mesh of list){
        if(!specialized&&!visibleBounds(mesh.bounds,this.cullPlanes))continue;
        if(mesh.material===4&&mesh.color===whiteMesh){visibleCanopy.push(mesh);continue;}
        if(mesh.material!==lastMaterial){
          lastMaterial=mesh.material;lastColor=null;
          if(specialized){u=this.staticMaterial06(lastMaterial);this.bindMeshView(u);}
          else gl.uniform1i(u.uMaterial,lastMaterial);
          if(lastMaterial===9)gl.uniform1f(u.uBelt,0);
          if(lastMaterial===33)gl.uniform1i(u.uCctvChannel,0);
        }
        if(mesh.color!==lastColor){lastColor=mesh.color;gl.uniform4fv(u.uColor,lastColor);}
        gl.bindVertexArray(mesh.vao);gl.drawElements(gl.TRIANGLES,mesh.count,gl.UNSIGNED_INT,0);
      }
      if(visibleCanopy.length){const c=this.use("canopy");this.meshViewUniforms(c);gl.uniform1i(c.uLeaves,4);
        for(const mesh of visibleCanopy){gl.bindVertexArray(mesh.vao);gl.drawElements(gl.TRIANGLES,mesh.count,gl.UNSIGNED_INT,0);}}
      this.bindMeshView(this.use("mesh"));
    }

    drawWater(camera,time,submerged,ripples) {
      const {gl,reflection,surface,visibleWater,tileRipples,rippleReach}=this;
      if(!visibleWater.length) return;
      const u=this.use("water");
      this.bindTexture(5,reflection.texture);
      gl.uniform1i(u.uReflection,5);
      gl.uniform1i(u.uReusedReflection,+Boolean(reflection.reused));
      if(reflection.reused) gl.uniformMatrix4fv(u.uReflectionVP,false,reflection.view.vp);
      gl.uniform1f(u.uTime,time);
      gl.uniformMatrix4fv(u.uVP,false,camera.vp);
      gl.uniform3fv(u.uEye,camera.at);
      gl.uniform1f(u.uSubmerged,submerged);
      gl.uniform2f(u.uSize,surface.w,surface.h);
      for(let i=0;i<ripples.length;i+=4) {
        const age=time-ripples[i+2], strength=ripples[i+3];
        const ring=waterRipples.origin+age*(waterRipples.speed+waterRipples.boost*Math.min(strength,1.6));
        rippleReach[i/4]=Math.max(ring+.54,.30+.48*strength+age*.58)+.002;
      }
      for(const mesh of visibleWater) {
        const {min,max}=mesh.bounds;
        let length=0;
        for(let i=0;i<ripples.length;i+=4) {
          const x=ripples[i], z=ripples[i+1], reach=rippleReach[i/4];
          const dx=Math.max(0,min[0]-x,x-max[0]), dz=Math.max(0,min[2]-z,z-max[2]);
          if(dx*dx+dz*dz>reach*reach) continue;
          tileRipples[length++]=x;
          tileRipples[length++]=z;
          tileRipples[length++]=ripples[i+2];
          tileRipples[length++]=ripples[i+3];
        }
        gl.uniform1i(u.uRippleCount,length/4);
        if(length) gl.uniform4fv(u.uRipples,tileRipples,0,length);
        gl.bindVertexArray(mesh.vao);
        gl.drawElements(gl.TRIANGLES,mesh.count,gl.UNSIGNED_INT,0);
      }
    }

    updateSecurity(view,time,world,props,objects) {
      const {gl}=this, scene=world.road.interior;
      let monitor=null, nearest=9;
      for(const tv of scene.monitors) {
        if(tv.picked || tv.powerLost) continue;
        const screen=point(tv.matrix,[0,.245,.235]), ray=minus(screen,view.at);
        const range=Math.hypot(...ray);
        if(range>=nearest || dot(view.forward,ray)<range*.36 || dot(direction(tv.matrix,[0,0,1]),ray)>=0) continue;
        monitor=tv;
        nearest=range;
      }
      this.securityFeed=null;
      if(!monitor) return;
      const channel=Math.floor(time/7)%monitor.cameras.length+1;
      const feed=monitor.cameras[channel-1];
      if(this.security?.monitor===monitor && this.security.channel===channel && time-this.security.at<.135) {
        this.securityFeed=this.security;
        return;
      }

      this.bindTexture(13,null);
      const target=this.security??=this.target(240,180);
      this.sky(target,feed,time,false);
      const fittings=Valley.lodging.objects(scene,feed.at,time);
      this.beginMeshes(feed.vp,feed.at,time,false,false,0,Valley.lodging.lights(scene,feed.at));
      this.drawLandscape(world.solid);
      this.drawForest(world);
      this.gl.depthFunc(this.gl.LESS);
      for(const {mesh,matrix,effect} of props) if(mesh.material!==33) this.draw(mesh,matrix,0,effect);
      for(const {mesh,matrix,effect} of fittings.opaque) this.draw(mesh,matrix,0,effect);
      for(const {mesh,matrix,belt} of objects) this.draw(mesh,matrix,belt);
      gl.enable(gl.BLEND);
      gl.depthMask(false);
      this.drawLandscape(world.road.glass);
      for(const {mesh,matrix} of fittings.glass) this.draw(mesh,matrix);
      gl.depthMask(true);
      Object.assign(target,{monitor,channel,at:time});
      this.securityFeed=target;
    }

    drawReflection(camera,time,world,props,interior,roomLights) {
      const {reflection}=this, previous=reflection.view;
      // Reproject while the camera is stable; refresh within 100 ms or on camera motion.
      if(previous && time-reflection.time<.10
        && dot(previous.forward,camera.forward)>.9997 && Math.hypot(...minus(previous.at,camera.at))<.22) {
        reflection.reused=true;
        return;
      }
      reflection.reused=false;
      reflection.view=camera;
      reflection.time=time;
      this.sky(reflection, camera, time, true);
      const mirrorVP=multiply(camera.vp,this.flip);
      this.beginMeshes(mirrorVP, [camera.at[0],-camera.at[1],camera.at[2]], time, true, false, 0, roomLights);
      const reflectedCamera={...camera,vp:mirrorVP,at:[camera.at[0],-camera.at[1],camera.at[2]],forward:[camera.forward[0],-camera.forward[1],camera.forward[2]]};
      const fittings=this.interiorVisible(interior,reflectedCamera,"reflection");
      this.drawLandscape(world.solid);
      this.queryInterior("reflection");
      this.drawForest(world);
      this.gl.depthFunc(this.gl.LESS);
      this.drawOpaqueBatch05(props);
      this.drawOpaqueBatch05(fittings.opaque);
    }


    drawForest(world) {
      if(!world.forestInstances?.length||!Valley.Forest)return;
      if(!this.forestInstances)this.forestInstances=new Valley.Forest(this,world.forestInstances);
      this.forestInstances.draw(this.cullPlanes);
    }

    applySunlight(camera,submerged) {
      const {gl,surface,sunMask,litSurface,sunlight}=this;
      const solar=Valley.sunlight.project(camera,submerged);
      if(!sunlight.enabled)solar.fade=0;
      this.sunProjection=solar;
      if(solar.fade<.001)return surface;
      gl.bindFramebuffer(gl.FRAMEBUFFER,sunMask.framebuffer);
      gl.viewport(0,0,sunMask.w,sunMask.h);
      gl.disable(gl.DEPTH_TEST);gl.disable(gl.BLEND);gl.depthMask(false);
      const mask=this.use("sunMask");
      this.bindTexture(5,surface.depth);gl.uniform1i(mask.uDepth,5);
      gl.uniform2fv(mask.uSun,solar.uv);gl.uniform2f(mask.uClip,camera.near,camera.far);
      gl.uniform1f(mask.uAspect,surface.w/surface.h);
      gl.bindVertexArray(this.fullscreen);gl.drawArrays(gl.TRIANGLES,0,3);
      if(sunlight.shafts<=0)return surface;
      gl.bindFramebuffer(gl.FRAMEBUFFER,litSurface.framebuffer);gl.viewport(0,0,litSurface.w,litSurface.h);
      const light=this.use("sunResolve");
      this.bindTexture(6,surface.texture);this.bindTexture(7,sunMask.texture);
      gl.uniform1i(light.uScene,6);gl.uniform1i(light.uSunMask,7);gl.uniform2fv(light.uSun,solar.uv);
      gl.uniform1f(light.uStrength,solar.fade*sunlight.shafts);
      gl.drawArrays(gl.TRIANGLES,0,3);
      return litSurface;
    }

    frame(camera, time, world, objects, held, particles, ripples, glass, blast, interaction, characters) {
      const {gl,reflection,surface,visibleWater}=this;
      this.blastLight=blast.light;
      const props = Valley.props.objects(world,camera.at);
      this.updateSecurity(camera,time,world,props,objects);
      const allInterior = Valley.lodging.objects(world.road.interior,camera.at,time);
      const interior=this.interiorVisible(allInterior,camera,"main");
      const roomLights = Valley.lodging.lights(world.road.interior,camera.at);
      const submerged = smooth(.008,.17,Valley.world.waterLevel(camera.at[0],camera.at[2])-camera.at[1]);
      setFrustum(this.cullPlanes,camera.vp);
      visibleWater.length=0;
      for(const mesh of world.water) {
        if(visibleBounds(mesh.bounds,this.cullPlanes)) visibleWater.push(mesh);
      }
      if (visibleWater.length && submerged<=.01 && visibleWater.some(m=>this.waterVisible(m,camera))) {
        this.drawReflection(camera,time,world,props,allInterior,roomLights);
      } else {
        reflection.view=null;
        reflection.reused=false;
      }

      this.sky(surface, camera, time, false, submerged);
      this.beginMeshes(camera.vp, camera.at, time, false, false, submerged, roomLights);
      this.drawLandscape(world.solid);
      this.queryInterior("main");
      this.queryWater();
      this.drawForest(world);
      this.gl.depthFunc(this.gl.LESS);
      this.drawOpaqueBatch05(props);
      this.drawOpaqueBatch05(interior.opaque);
      this.drawOpaqueBatch05(objects);
      this.drawParts(characters);
      // Interaction meshes share the world's depth buffer all the way to the grip point.
      this.drawParts(interaction);

      gl.enable(gl.BLEND);
      gl.depthMask(false);
      this.drawLandscape(world.road.glass);
      for (const {mesh,matrix} of interior.glass) this.draw(mesh,matrix);
      for (const { mesh, matrix } of glass) this.draw(mesh,matrix);
      this.drawWater(camera,time,submerged,ripples);

      if(blast.data.length) {
        const p=this.use("plume");
        gl.uniformMatrix4fv(p.uVP,false,camera.vp);
        gl.uniformMatrix3fv(p.uAxes,false,camera.axes);
        gl.bindVertexArray(this.plumeVAO);
        gl.bindBuffer(gl.ARRAY_BUFFER,this.plumeBuffer);
        gl.bufferData(gl.ARRAY_BUFFER,blast.data,gl.DYNAMIC_DRAW);
        gl.drawArraysInstanced(gl.TRIANGLE_STRIP,0,4,blast.data.length/9);
      }

      if (particles.length) {
        const p = this.use("particles");
        gl.uniformMatrix4fv(p.uVP,false,camera.vp);
        gl.uniform2f(p.uSize,surface.w,surface.h);
        gl.bindVertexArray(this.particleVAO);
        gl.bindBuffer(gl.ARRAY_BUFFER,this.particleBuffer);
        gl.bufferData(gl.ARRAY_BUFFER,particles,gl.DYNAMIC_DRAW);
        gl.drawArrays(gl.POINTS,0,particles.length/12);
      }

      const resolved=this.applySunlight(camera,submerged);
      gl.bindFramebuffer(gl.FRAMEBUFFER,resolved.framebuffer);
      gl.viewport(0,0,resolved.w,resolved.h);
      gl.depthMask(true);gl.enable(gl.DEPTH_TEST);
      gl.disable(gl.BLEND);
      gl.clear(gl.DEPTH_BUFFER_BIT);
      this.beginMeshes(camera.projection, [0,0,0], time, false, true, submerged);
      this.drawParts(held.opaque);
      gl.enable(gl.BLEND);
      gl.depthMask(false);
      if (held.glass) this.drawParts(Array.isArray(held.glass)?held.glass:[held.glass]);
      gl.depthMask(true);

      gl.bindFramebuffer(gl.FRAMEBUFFER,null);
      gl.viewport(0,0,surface.w,surface.h);
      gl.disable(gl.DEPTH_TEST);
      gl.disable(gl.BLEND);
      const f = this.use("film");
      this.bindTexture(6,resolved.texture);
      gl.uniform1i(f.uScene,6);
      this.bindTexture(7,this.sunMask.texture);gl.uniform1i(f.uSunMask,7);
      gl.uniform4f(f.uSunlight,...this.sunProjection.uv,this.sunProjection.fade,surface.w/surface.h);
      gl.uniform1f(f.uFlareStrength,this.sunlight.flare);
      gl.uniform2f(f.uSize,surface.w,surface.h);
      gl.uniform1f(f.uTime,time);
      gl.uniform1f(f.uBlastExposure,blast.exposure);
      gl.bindVertexArray(this.fullscreen);
      gl.drawArrays(gl.TRIANGLES,0,3);
    }
  }

  return { clamp, mix, smooth, plus, minus, times, dot, cross, unit, rgb, random, multiply, transform, direction, point, camera, Builder, Renderer, waterRipples, cutoutLayout, maxSkinJoints, setFrustum, visibleBounds, isDefaultMeshColor:c=>c===whiteMesh };
})();
