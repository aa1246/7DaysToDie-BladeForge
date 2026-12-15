"""Original fictional video-game cosmetic. Coordinates are abstract Unity visual units.
Run blender -b -t 4 -P art/build_clearing.py -- OUTPUT_DIRECTORY.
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
 ('Graphite-grey face',(79,86,87),.64,.57),
 ('Muted abrasion rim',(143,152,147),.66,.42),
 ('Rough slate facet',(58,67,67),.50,.61),
 ('Dark olive grip',(48,59,42),.02,.86),
 ('Raised moss-gray grip detail',(81,90,67),.02,.74),
 ('Faded oxide pigment',(104,91,69),.61,.62),
 ('Black oxide fittings',(52,54,60),.62,.67),
 ('Charcoal inlay',(42,47,45),.13,.72)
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

# Decorative game silhouette, intentionally broad with a blunt rounded end.
stations=[
 (.098,-.042,.047,.014),(.162,-.051,.054,.016),(.237,-.056,.059,.016),
 (.354,-.067,.062,.017),(.368,-.062,.063,.017),(.390,-.072,.066,.017),
 (.523,-.084,.071,.015),(.641,-.110,.077,.014),(.727,-.115,.077,.013),
 (.778,-.099,.070,.010),(.812,-.065,.046,.008),(.821,-.044,.037,.006)
]
blade=[]
for z,edge,back,d in stations:
 span=back-edge;r=edge+span*.31;s=back-span*.21
 blade.append([(edge,-.004,z),(r,-d*.87,z),(s,-d,z),(back,-d*.49,z),
               (back,d*.53,z),(s,d,z),(r,d*.90,z),(edge,.004,z)])
volume('A / broad asymmetric visual',blade,[1,0,2,6,2,0,1,1],0)
def oval(z,w,d,skew=0,c=0,n=10):
 return [(c+math.cos(t)*w, math.sin(t)*d, z+math.cos(t)*skew) for t in (math.tau*i/n for i in range(n))]
volume('B / olive synthetic grip', [
 oval(-.339,.032,.021,0,-.004),oval(-.305,.045,.028,.004,-.008),oval(-.228,.049,.032,.003,-.011),
 oval(-.145,.040,.029,0,-.009),oval(-.031,.046,.032,0,-.007),oval(.073,.040,.027,0,-.004),
 oval(.119,.038,.024)], [3,3,4,3,3,4,3,3,4,3],3)
for i in range(5):
 z=-.261+.060*i
 volume('C%02d / dark visual ribs'%i,[oval(z,.043,.030,-.009,-.008),
  oval(z+.008,.047,.033,-.009,-.008),oval(z+.019,.045,.033,-.009,-.008),
  oval(z+.022,.042,.029,-.009,-.008)],[7,3,4,3,7,3,4,3,7,3],3)
volume('D / offset dark oxide accent', [
 oval(.078,.038,.027),oval(.089,.053,.034,.007),oval(.108,.054,.035,.006),oval(.121,.044,.027)],
 [6,2,5,6,2,6,2,5,6,2],6)
volume('E / scuffed caps', [
 oval(-.352,.031,.021,-.008,-.005),oval(-.347,.039,.026,-.006,-.006),
 oval(-.328,.043,.029,-.006,-.006),oval(-.317,.040,.027,-.006,-.008)],[2,6,6,5,2,6,6,5,6,2],6)
# Flat, muted surface chips are texture-like graphics, not functional detail.
def accent(x,z,w,h,mat):
 for side in (-1,1):
  base=side*.0176
  pts=[(x-w,base,z),(x-w*.5,base,z+h*.24),(x+w,base,z+h),(x+w*.47,base,z+h*.66)]
  shape('Face weathering',pts,[tuple(range(4)) if side<0 else tuple(reversed(range(4)))],mat)
for i,(x,z,w,h) in enumerate([(.025,.28,.009,.063),(.036,.449,.007,.091),(.032,.58,.009,.046),(-.007,.598,.005,.053)]):
 accent(x,z,w,h,5 if i in (0,2) else 2)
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
with (O/'ClearingMachete.mse').open('wb') as f:
 f.write(struct.pack('<4sii',b'MSE1',len(V),len(M)))
 for p in V:f.write(struct.pack('<8f',*p))
 for (name,c,met,rough),idx in zip(palette,parts):
  f.write(struct.pack('<3Bffi',*c,met,rough,len(idx)));f.write(struct.pack('<%dH'%len(idx),*idx))
print('Clearing MSE1 export:',len(V)//3,'triangles,',len(M),'materials')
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
S.collection.objects.link(cam);S.camera=cam;cam.location=(.32,-1.8,.59);aim(cam,(-.01,0,.235))
cam.rotation_euler.rotate_axis('Z',math.radians(-36))
c.type='ORTHO';c.ortho_scale=1.34
S.render.engine='CYCLES';S.cycles.samples=30;S.cycles.use_denoising=False
S.view_settings.view_transform='AgX';S.render.film_transparent=True
S.render.image_settings.file_format='PNG';S.render.image_settings.color_mode='RGBA'
S.render.resolution_x=S.render.resolution_y=768;S.render.resolution_percentage=100
S.render.filepath=str(O/'ClearingMachete-preview.png')
bpy.ops.object.select_all(action='DESELECT');objects[0].select_set(True);bpy.context.view_layer.objects.active=objects[0]
bpy.ops.wm.save_as_mainfile(filepath=str(O/'ClearingMachete.blend'),compress=True)
bpy.ops.render.render(write_still=True)
