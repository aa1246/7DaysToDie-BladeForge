"""Offline studio render from exactly the exported digital game meshes."""
import math
from pathlib import Path
import struct
import sys
import bpy
from mathutils import Vector

args=sys.argv[sys.argv.index('--')+1:]
assets,out,map_dir=map(Path,args[:3])
hero=args[3] if len(args)>3 else None
bpy.ops.wm.read_factory_settings(use_empty=True)

def material(label,c,metal,rough):
 m=bpy.data.materials.new(label);m.use_nodes=True
 ns=m.node_tree.nodes;link=m.node_tree.links.new
 p=ns.get('Principled BSDF')
 enc=(tuple((x / 255) ** 2.0 for x in c) + (1,))
 p.inputs['Base Color'].default_value=enc
 p.inputs['Metallic'].default_value=metal*.60
 p.inputs['Roughness'].default_value=rough
 def image(name, linear=False):
  t=ns.new('ShaderNodeTexImage')
  t.image=bpy.data.images.load(str(map_dir/(label+'_'+name+'.png')))
  if linear:t.image.colorspace_settings.name='Non-Color'
  return t
 if label!='Fine charcoal wool':
  link(image('albedo').outputs['Color'],p.inputs['Base Color'])
  t=image('normal',True);n=ns.new('ShaderNodeNormalMap');n.inputs['Strength'].default_value=.77
  link(t.outputs['Color'],n.inputs['Color']);link(n.outputs['Normal'],p.inputs['Normal'])
  link(image('finish.metal',True).outputs['Color'],p.inputs['Metallic'])
  link(image('finish.rough',True).outputs['Color'],p.inputs['Roughness'])
 return m

names=['Seax','Tanto','ClearingMachete','Bowie','Kukri','Tang','Arcback','Sawback','Broadcleaver']
for idx,name in enumerate(names):
 b=(assets/f'{name}.mse').read_bytes();magic,n,materials=struct.unpack_from('<4sii',b);assert magic==b'MSE1'
 coords=[struct.unpack_from('<8f',b,12+j*32) for j in range(n)]
 off=12+32*n
 lo,hi=min(v[1] for v in coords),max(v[1] for v in coords)
 zlow=min(v[2] for v in coords); scale=2.24/(hi-lo)
 loc_x=(-2.56,0,2.56)[idx%3];loc_y=(1.46,0,-1.46)[idx//3]
 theta=(.085,.144,.063)[idx%3]
 c,s=math.cos(theta),math.sin(theta)
 verts=[]; normals=[]
 for x,y,z,nx,ny,nz,_,_ in coords:
  u,v=(y-(lo+hi)*.5)*scale,x*scale
  verts.append((loc_x+u*c-v*s,loc_y+u*s+v*c,.033+(z-zlow)*scale))
  normals.append((ny*c-nx*s,ny*s+nx*c,nz))
 fac=[]; ids=[]; mats=[]
 for it in range(materials):
  r,g,blue,m,ro,k=struct.unpack_from('<3Bffi',b,off);off+=15
  index=struct.unpack_from(f'<{k}H',b,off);off+=k*2
  fac.extend((index[i],index[i+2],index[i+1]) for i in range(0,k,3));ids.extend([it]*(k//3))
  mats.append(material(f'{name}_{it}',(r,g,blue),m,ro))
 mesh=bpy.data.meshes.new(name);mesh.from_pydata(verts,[],fac);mesh.update()
 obj=bpy.data.objects.new(name,mesh);bpy.context.scene.collection.objects.link(obj)
 for m in mats:mesh.materials.append(m)
 uv=mesh.uv_layers.new()
 for poly,i in zip(mesh.polygons,ids):
  poly.material_index=i;poly.use_smooth=True
  for j in poly.loop_indices:
   x=coords[mesh.loops[j].vertex_index]
   uv.data[j].uv=(x[6],x[7])
 mesh.normals_split_custom_set_from_vertices(normals)

def aim(obj,at):obj.rotation_euler=(Vector(at)-obj.location).to_track_quat('-Z','Y').to_euler()
def area(label,xyz,at,energy,size,color):
 dat=bpy.data.lights.new(label,'AREA');dat.energy=energy;dat.shape='DISK';dat.size=size;dat.color=color
 obj=bpy.data.objects.new(label,dat);bpy.context.collection.objects.link(obj);obj.location=xyz;aim(obj,at)
bpy.ops.mesh.primitive_plane_add(size=200)
bg=bpy.context.object;bg.data.materials.append(material('Fine charcoal wool',(23,25,28),0,.86))
area('Soft main',(-3.6,-2.4,5),(0,0,0),465,5.7,(1,.94,.84))
area('Top edge',(2.9,3.4,5),(0,0,0),590,4.9,(.80,.90,1))
area('Front fill',(1.2,-1.5,4),(0,0,0),124,4.4,(.92,.95,1))
world=bpy.data.worlds.new('Studio bounce');world.use_nodes=True
world.node_tree.nodes.get('Background').inputs[0].default_value=(.055,.063,.08,1)
world.node_tree.nodes.get('Background').inputs[1].default_value=.21
scene=bpy.context.scene;scene.world=world
camera=bpy.data.cameras.new('Survey');camera.type='ORTHO';camera.ortho_scale=8.12
o=bpy.data.objects.new('Survey',camera);bpy.context.collection.objects.link(o);o.location=(0,-.64,10.5);aim(o,(0,-.05,0));scene.camera=o
if hero:
 selected=bpy.data.objects.get(hero)
 for name in names:bpy.data.objects[name].hide_render=(name!=hero)
 index=names.index(hero)
 off_x=(-2.56,0,2.56)[index%3];off_y=(1.46,0,-1.46)[index//3]
 selected.location=(-off_x,-off_y,0)
 camera.ortho_scale=2.75
 o.location=(.11,-.58,3.85)
 aim(o,(0,0,.10))
scene.render.engine='CYCLES';scene.cycles.samples=36;scene.cycles.use_denoising=False
scene.render.resolution_x=1920;scene.render.resolution_y=1200;scene.render.resolution_percentage=100
if hero:scene.render.resolution_x=1400;scene.render.resolution_y=760
scene.render.image_settings.file_format='JPEG';scene.render.image_settings.quality=91
scene.view_settings.view_transform='AgX'
scene.render.filepath=str(out)
bpy.ops.render.render(write_still=True)
