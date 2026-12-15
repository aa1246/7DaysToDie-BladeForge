"""Original fictional video-game cosmetic. Coordinates are abstract Unity visual units.
Run blender -b -t 4 -P art/build_kukri.py -- OUTPUT_DIRECTORY.
Emits editable Blender source, MSE1 mesh matching the Seax importer and a PNG render.
"""
import math, pathlib, struct, sys
import bpy
from mathutils import Vector
O=pathlib.Path(sys.argv[sys.argv.index('--')+1]).resolve();O.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
S=bpy.context.scene
bpy.context.preferences.filepaths.save_version=0
palette=[
 ('Oxidized blue gray',(88,103,109),.61,.63),
 ('Weathered grey highlight',(148,159,158),.58,.53),
 ('Burnished shadow facet',(57,67,71),.58,.64),
 ('Warm dark grip',(59,47,42),.03,.82),
 ('Worn ochre marks',(126,98,68),.04,.74),
 ('Muted copper tint',(111,93,74),.60,.61),
 ('Blackened metal',(52,57,59),.61,.68),
 ('Quiet red inlay',(106,51,45),.04,.83)
]
def lin(n):
 n/=255
 return n/12.92 if n<=.04045 else ((n+.055)/1.055)**2.4
M=[]
for name,rgb,metal,rough in palette:
 m=bpy.data.materials.new(name);m.use_nodes=True
 m.diffuse_color=tuple(lin(v) for v in rgb)+(1,)
 N=m.node_tree.nodes; L=m.node_tree.links
 P=N.get('Principled BSDF'); P.inputs['Metallic'].default_value=metal; P.inputs['Roughness'].default_value=rough
 T=N.new('ShaderNodeTexNoise');T.inputs['Scale'].default_value=79;T.inputs['Detail'].default_value=3
 C=N.new('ShaderNodeTexCoord');L.new(C.outputs['Object'],T.inputs['Vector'])
 X=N.new('ShaderNodeMixRGB');X.blend_type='MULTIPLY';X.inputs[0].default_value=.46;X.inputs[1].default_value=m.diffuse_color
 L.new(T.outputs['Fac'],X.inputs[2]);L.new(X.outputs[0],P.inputs['Base Color'])
 B=N.new('ShaderNodeBump');B.inputs['Distance'].default_value=.0017;B.inputs['Strength'].default_value=.17
 L.new(T.outputs['Fac'],B.inputs['Height']);L.new(B.outputs['Normal'],P.inputs['Normal'])
 M.append(m)
objects=[]
def shape(name,verts,faces,materials):
 me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.validate();me.update()
 ob=bpy.data.objects.new(name,me);S.collection.objects.link(ob)
 for m in M: me.materials.append(m)
 for i,p in enumerate(me.polygons): p.material_index=materials[i] if not isinstance(materials,int) else materials
 bpy.ops.object.select_all(action='DESELECT');ob.select_set(True);bpy.context.view_layer.objects.active=ob
 bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.normals_make_consistent(inside=False);bpy.ops.object.mode_set(mode='OBJECT')
 objects.append(ob)
 return ob
def volume(name,rings,colors,cap):
 n=len(rings[0]);v=[x for ring in rings for x in ring]
 f=[tuple(reversed(range(n)))]; m=[cap]
 for j in range(len(rings)-1):
  for i in range(n):
   a=j*n+i;b=j*n+(i+1)%n
   f.append((a,b,b+n,a+n));m.append(colors[i])
 f.append(tuple(range(len(v)-n,len(v))));m.append(cap)
 return shape(name,v,f,m)

# Original stylized game asset; abstract rendering coordinates, not real-world measurements.
rows=[(.054,-.025,.054,.013),(.133,-.038,.054,.014),(.258,-.071,.024,.015),
 (.361,-.126,-.010,.017),(.454,-.197,-.042,.018),(.521,-.215,-.052,.018),
 (.586,-.219,-.066,.017),(.650,-.207,-.091,.013),(.704,-.179,-.122,.010),(.723,-.165,-.144,.006)]
rings=[]
for v,l,r,d in rows:
 w=r-l; a=l+w*.26;b=r-w*.24
 rings.append([(l,-.004,v),(a,-d*.82,v),(b,-d,v),(r,-d*.54,v),
               (r,d*.59,v),(b,d,v),(a,d*.85,v),(l,.004,v)])
volume('Aged curved game silhouette',rings,[1,0,2,6,2,0,1,1],0)
def oval(y,w,d,skew=0,center=0,n=12):
 return [(center+math.cos(t)*w,math.sin(t)*d,y+math.cos(t)*skew) for t in (math.tau*i/n for i in range(n))]
volume('Wood-tone game grip',[
 oval(-.350,.034,.019,.002,.004),oval(-.325,.049,.026,.006,.004),oval(-.268,.047,.028,.005,.004),
 oval(-.209,.039,.027,.002,.007),oval(-.105,.046,.029,-.001,.005),oval(-.016,.042,.028,-.004,.004),
 oval(.063,.035,.022,-.007,.001)], [3,3,4,3,3,4,3,3,4,3,3,4],3)
for i in range(4):
 y=-.271+i*.067
 volume('Faded color bands',[
  oval(y,.043,.031,.010,.004),oval(y+.005,.047,.032,.010,.004),oval(y+.016,.044,.030,.010,.004)],
  [7,3,4,7,3,4,7,3,4,7,3,4],7)
volume('Dark inlay near game grip',[
 oval(.029,.041,.030,-.011,.002),oval(.048,.054,.033,-.011,.002),
 oval(.072,.052,.033,-.009,.002),oval(.084,.044,.024,-.008,.002)], [6,2,5,6,2,5,6,2,5,6,2,5],5)
volume('Gray end detail',[
 oval(-.365,.030,.020,.004,.004),oval(-.354,.044,.024,.004,.004),oval(-.343,.045,.027,.003,.004)],
 [6,5,6,6,5,6,6,5,6,6,5,6],6)
for i,(x,y,w,h) in enumerate([(-.05,.249,.006,.042),(-.079,.343,.008,.062),(-.135,.462,.006,.063),(-.160,.537,.004,.055)]):
 for sign in (-1,1):
  d=sign*.0173
  shape('Muted patina flecks',[(x-w,d,y),(x-w*.3,d,y+h*.2),(x+w,d,y+h),(x+w*.42,d,y+h*.64)],
        [(0,1,2,3) if sign<0 else (3,2,1,0)],2 if i%2 else 5)
V=[];parts=[[] for m in M]
for o in objects:
 m=o.data;m.calc_loop_triangles()
 for t in m.loop_triangles:
  ix=[]
  for l in t.loops:
   p=m.vertices[m.loops[l].vertex_index].co;n=m.corner_normals[l].vector
   ix.append(len(V));V.append((p.x,p.z,p.y,n.x,n.z,n.y,p.x*5+p.y*.8,p.z*3.6))
  parts[t.material_index].extend((ix[0],ix[2],ix[1]))
assert len(V)<=4096 and all(parts)
with (O/'Kukri.mse').open('wb') as f:
 f.write(struct.pack('<4sii',b'MSE1',len(V),len(M)))
 for p in V:f.write(struct.pack('<8f',*p))
 for (name,c,met,rough),idx in zip(palette,parts):
  f.write(struct.pack('<3Bffi',*c,met,rough,len(idx)));f.write(struct.pack('<%dH'%len(idx),*idx))
print('Kukri MSE1 export:',len(V)//3,'triangles,',len(M),'materials')
def aim(o,p):o.rotation_euler=(Vector(p)-o.location).to_track_quat('-Z','Y').to_euler()
def spot(name,pos,color,power,size):
 d=bpy.data.lights.new(name,'AREA');d.color=color;d.energy=power;d.shape='DISK';d.size=size
 o=bpy.data.objects.new(name,d);S.collection.objects.link(o);o.location=pos;aim(o,(-.01,0,.23))
w=bpy.data.worlds.new('Soft cool studio');w.use_nodes=True
w.node_tree.nodes.get('Background').inputs[0].default_value=(.24,.30,.39,1)
w.node_tree.nodes.get('Background').inputs[1].default_value=.36;S.world=w
spot('Blade sheen',(-.56,-.42,.92),(.84,.92,1),36,1.0)
spot('Warm moss fill',(.55,-.36,.45),(1,.83,.63),16,.72)
spot('Cool rim',(.41,.41,.73),(.82,.92,1),41,.75)
c=bpy.data.cameras.new('Game icon camera');cam=bpy.data.objects.new('Game icon camera',c)
S.collection.objects.link(cam);S.camera=cam;cam.location=(.32,-1.8,.59);aim(cam,(-.075,0,.18))
cam.rotation_euler.rotate_axis('Z',math.radians(-39))
c.type='ORTHO';c.ortho_scale=1.23
S.render.engine='CYCLES';S.cycles.samples=24;S.cycles.use_denoising=False
S.view_settings.view_transform='AgX';S.render.film_transparent=True
S.render.image_settings.file_format='PNG';S.render.image_settings.color_mode='RGBA'
S.render.resolution_x=S.render.resolution_y=768;S.render.resolution_percentage=100
S.render.filepath=str(O/'Kukri-preview.png')
bpy.ops.object.select_all(action='DESELECT');objects[0].select_set(True);bpy.context.view_layer.objects.active=objects[0]
bpy.ops.wm.save_as_mainfile(filepath=str(O/'Kukri.blend'),compress=True)
bpy.ops.render.render(write_still=True)
