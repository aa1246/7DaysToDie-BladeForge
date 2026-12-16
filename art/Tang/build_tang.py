"""Original fictional video-game cosmetic. Coordinates are abstract Unity visual units.
Run blender -b -t 4 -P art/build_tang.py -- OUTPUT_DIRECTORY.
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
 ('Storm grey',(114,126,132),.58,.58),
 ('Bright worn accent',(161,167,169),.67,.44),
 ('Smoky blue facet',(60,72,78),.57,.67),
 ('Night lacquer',(39,36,40),.10,.75),
 ('Dark burgundy thread',(106,48,50),.02,.80),
 ('Antique bronze trim',(142,112,64),.56,.59),
 ('Graphite fittings',(47,49,56),.60,.70),
 ('Muted red seal',(126,52,48),.02,.65)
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

# Non-functional game art: highly simplified silhouette; abstract visual coordinates.
rows=[(.084,-.036,.037,.011),(.217,-.038,.038,.012),(.383,-.040,.039,.012),
 (.553,-.040,.043,.011),(.715,-.040,.047,.010),(.809,-.032,.049,.009),(.884,-.005,.038,.006),
 (.914,.022,.029,.004)]
rings=[]
for v,l,r,d in rows:
 w=r-l; a=l+w*.28;b=r-w*.23
 rings.append([(l,-.003,v),(a,-d*.85,v),(b,-d,v),(r,-d*.55,v),
               (r,d*.57,v),(b,d,v),(a,d*.88,v),(l,.003,v)])
volume('Cold grey, straight game silhouette',rings,[1,0,2,6,2,0,1,1],0)
def oval(y,w,d,skew=0,center=0,n=12):
 return [(center+math.cos(t)*w,math.sin(t)*d,y+math.cos(t)*skew) for t in (math.tau*i/n for i in range(n))]
volume('Dark lacquer grip appearance',[
 oval(-.314,.028,.018),oval(-.285,.034,.023),oval(-.222,.035,.024),oval(-.124,.034,.024),
 oval(-.028,.036,.026),oval(.056,.032,.023)], [3,4,3,3,4,3,3,4,3,3,4,3],3)
for i in range(7):
 y=-.266+i*.043
 volume('Wine-red decorative bands',[
  oval(y,.035,.025,.015),oval(y+.007,.038,.027,.015),oval(y+.015,.036,.025,.015)],
  [4,3,7,4,3,7,4,3,7,4,3,7],7)
volume('Dark oval medallion accent',[
 oval(.040,.043,.024),oval(.047,.065,.029),oval(.062,.067,.030),oval(.077,.048,.025)],
 [6,5,6,2,5,6,6,5,6,2,5,6],6)
volume('Antique trim at grip end',[
 oval(-.343,.026,.018),oval(-.334,.033,.023),oval(-.312,.034,.023)],
 [5,6,5,6,5,6,5,6,5,6,5,6],5)
for i,(x,y,w,h) in enumerate([(.003,.203,.004,.069),(.014,.316,.004,.078),(-.008,.523,.004,.08),(.007,.661,.004,.049)]):
 for sign in (-1,1):
  d=sign*.0118
  shape('Subtle matte fleck',[(x-w,d,y),(x-w*.3,d,y+h*.2),(x+w,d,y+h),(x+w*.42,d,y+h*.64)],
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
with (O/'Tang.mse').open('wb') as f:
 f.write(struct.pack('<4sii',b'MSE1',len(V),len(M)))
 for p in V:f.write(struct.pack('<8f',*p))
 for (name,c,met,rough),idx in zip(palette,parts):
  f.write(struct.pack('<3Bffi',*c,met,rough,len(idx)));f.write(struct.pack('<%dH'%len(idx),*idx))
print('Tang MSE1 export:',len(V)//3,'triangles,',len(M),'materials')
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
S.collection.objects.link(cam);S.camera=cam;cam.location=(.32,-1.8,.59);aim(cam,(.003,0,.295))
cam.rotation_euler.rotate_axis('Z',math.radians(-48))
c.type='ORTHO';c.ortho_scale=1.40
S.render.engine='CYCLES';S.cycles.samples=24;S.cycles.use_denoising=False
S.view_settings.view_transform='AgX';S.render.film_transparent=True
S.render.image_settings.file_format='PNG';S.render.image_settings.color_mode='RGBA'
S.render.resolution_x=S.render.resolution_y=768;S.render.resolution_percentage=100
S.render.filepath=str(O/'Tang-preview.png')
bpy.ops.object.select_all(action='DESELECT');objects[0].select_set(True);bpy.context.view_layer.objects.active=objects[0]
bpy.ops.wm.save_as_mainfile(filepath=str(O/'Tang.blend'),compress=True)
bpy.ops.render.render(write_still=True)
