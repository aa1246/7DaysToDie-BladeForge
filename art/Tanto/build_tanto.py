"""Original fictional video-game cosmetic. Coordinates are abstract Unity visual units.
Run blender -b -t 4 -P art/build_tanto.py -- OUTPUT_DIRECTORY.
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
 ('Blue-black mottled face',(46,55,68),.64,.57),
 ('Fine cool edge',(142,155,169),.66,.42),
 ('Dark spine facet',(31,38,48),.50,.61),
 ('Charcoal cord body',(38,38,42),.02,.86),
 ('Cord fold sheen',(72,68,67),.02,.74),
 ('Weathered brass transition',(112,88,54),.61,.62),
 ('Black oxide fittings',(52,54,60),.62,.67),
 ('Matte inlay',(57,66,69),.13,.72)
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

# Authored broad profile: simple dark outline with a clean angular termination.
stations=[
 (.099,-.057,.047,.015),(.157,-.062,.051,.017),
 (.307,-.067,.050,.016),(.451,-.064,.051,.015),
 (.511,-.058,.048,.014),(.594,.003,.041,.010),
 (.624,.036,.0375,.002)
]
blade=[]
for z,edge,back,d in stations:
 span=back-edge;r=edge+span*.34; s=back-span*.20
 blade.append([(edge,0,z),(r,-d*.88,z),(s,-d,z),(back,-d*.50,z),
               (back,d*.50,z),(s,d,z),(r,d*.88,z)])
volume('A / clean angular blade art',blade,[1,0,2,2,2,0,1],0)

def oval(z,w,d,skew=0,c=0,n=10):
 return [(c+math.cos(t)*w, math.sin(t)*d, z+math.cos(t)*skew) for t in (math.tau*i/n for i in range(n))]
volume('B / charcoal cloth substrate', [
 oval(-.338,.034,.022),oval(-.305,.038,.026),oval(-.17,.037,.028,-.002,-.004),
 oval(-.04,.036,.026,0,-.003),oval(.078,.034,.024,0,-.002),oval(.115,.034,.024)], [3]*10,3)
# Narrow diagonal highlight bands over a low-profile cloth body. The accent
# rhombi are surface motifs, not lacing instructions.
for i in range(8):
 z=-.303+.046*i
 volume('C%02d / trailing wrap ridge'%i,[oval(z,.038,.029,.016,-.003),
    oval(z+.004,.041,.030,.016,-.003),oval(z+.017,.040,.030,.016,-.003),oval(z+.022,.037,.027,.016,-.003)],
    [4 if (j+i)%5==1 else 3 for j in range(10)],3)
 for side in (-1,1):
  dx=.010 if i%2 else -.009
  p=[(dx-.006,side*.029,z+.017),(dx,side*.0305,z+.023),(dx+.006,side*.029,z+.017),(dx,side*.0305,z+.011)]
  shape('Matte inset accent',p,[tuple(range(4)) if side<0 else tuple(reversed(range(4)))],7)
volume('D / subtle brass band', [oval(.072,.037,.028),oval(.082,.038,.028),
    oval(.096,.038,.029),oval(.101,.037,.027)], [5]*10,5)
volume('E / small oxidized transition', [oval(.103,.041,.028),oval(.112,.047,.033),
    oval(.125,.048,.032),oval(.133,.043,.029)], [6,6,5,6,6,6,6,5,6,6],6)
volume('F / dark capped edge', [oval(-.351,.032,.022),oval(-.342,.038,.028),
    oval(-.325,.039,.029),oval(-.319,.038,.026)], [6]*10,6)

V=[];parts=[[] for m in M]
for o in objects:
 m=o.data;m.calc_loop_triangles()
 for t in m.loop_triangles:
  ix=[]
  for l in t.loops:
   p=m.vertices[m.loops[l].vertex_index].co;n=m.corner_normals[l].vector
   ix.append(len(V));V.append((p.x,p.z,p.y,n.x,n.z,n.y,p.x*5+p.y*.8,p.z*3.6))
  parts[t.material_index].extend((ix[0],ix[2],ix[1]))
assert len(V)<=4096 and all(len(i)>0 for i in parts)
with (O/'Tanto.mse').open('wb') as f:
 f.write(struct.pack('<4sii',b'MSE1',len(V),len(M)))
 for p in V:f.write(struct.pack('<8f',*p))
 for (name,c,met,rough),idx in zip(palette,parts):
  f.write(struct.pack('<3Bffi',*c,met,rough,len(idx)));f.write(struct.pack('<%dH'%len(idx),*idx))
print('Tanto MSE1 export:',len(V)//3,'triangles,',len(M),'materials')

def aim(o,p):o.rotation_euler=(Vector(p)-o.location).to_track_quat('-Z','Y').to_euler()
def spot(name,pos,color,power,size):
 d=bpy.data.lights.new(name,'AREA');d.color=color;d.energy=power;d.shape='DISK';d.size=size
 o=bpy.data.objects.new(name,d);S.collection.objects.link(o);o.location=pos;aim(o,(0,0,.13))
w=bpy.data.worlds.new('Soft cool studio');w.use_nodes=True
w.node_tree.nodes.get('Background').inputs[0].default_value=(.24,.30,.39,1)
w.node_tree.nodes.get('Background').inputs[1].default_value=.39;S.world=w
spot('Left blade sheen',(-.56,-.42,.72),(.84,.92,1),31,1.0)
spot('Soft brass transition',(.55,-.36,.45),(1,.81,.58),20,.72)
spot('Cool rim',(.41,.41,.48),(.82,.92,1),36,.75)
c=bpy.data.cameras.new('Game icon camera');cam=bpy.data.objects.new('Game icon camera',c)
S.collection.objects.link(cam);S.camera=cam;cam.location=(.32,-1.8,.52);aim(cam,(0,0,.136))
cam.rotation_euler.rotate_axis('Z',math.radians(-43))
c.type='ORTHO';c.ortho_scale=1.12
S.render.engine='CYCLES';S.cycles.samples=30;S.cycles.use_denoising=False
S.view_settings.view_transform='AgX';S.render.film_transparent=True
S.render.image_settings.file_format='PNG';S.render.image_settings.color_mode='RGBA'
S.render.resolution_x=S.render.resolution_y=768;S.render.resolution_percentage=100
S.render.filepath=str(O/'Tanto-preview.png')
bpy.ops.object.select_all(action='DESELECT');objects[0].select_set(True);bpy.context.view_layer.objects.active=objects[0]
bpy.ops.wm.save_as_mainfile(filepath=str(O/'Tanto.blend'),compress=True)
bpy.ops.render.render(write_still=True)
