"""Offline studio render from exactly the exported digital game meshes."""
import math
from pathlib import Path
import struct
import sys
import bpy
from mathutils import Vector

args=sys.argv[sys.argv.index('--')+1:]
assets,out=map(Path,args)
bpy.ops.wm.read_factory_settings(use_empty=True)

def material(label,c,metal,rough):
 m=bpy.data.materials.new(label);m.use_nodes=True
 ns=m.node_tree.nodes;link=m.node_tree.links.new
 p=ns.get('Principled BSDF')
 enc=(tuple((x / 255) ** 2.0 for x in c) + (1,))
 p.inputs['Base Color'].default_value=enc
 p.inputs['Metallic'].default_value=metal*.60
 p.inputs['Roughness'].default_value=rough
 tex=ns.new('ShaderNodeTexNoise');tex.inputs['Scale'].default_value=116
 tex.inputs['Roughness'].default_value=.67
 tex.inputs['Detail'].default_value=3
 bump=ns.new('ShaderNodeBump')
 bump.inputs['Strength'].default_value=.28 if metal>.45 else .56
 bump.inputs['Distance'].default_value=.0045
 link(tex.outputs['Fac'],bump.inputs['Height']);link(bump.outputs['Normal'],p.inputs['Normal'])
 ramp=ns.new('ShaderNodeValToRGB')
 ramp.color_ramp.elements[0].color=tuple(c*.77 for c in enc[:3])+(1,)
 ramp.color_ramp.elements[1].color=tuple(min(1,c*1.18+.002) for c in enc[:3])+(1,)
 link(tex.outputs['Fac'],ramp.inputs[0]);link(ramp.outputs['Color'],p.inputs['Base Color'])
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
 for poly,i in zip(mesh.polygons,ids):poly.material_index=i;poly.use_smooth=True
 mesh.normals_split_custom_set_from_vertices(normals)

def aim(obj,at):obj.rotation_euler=(Vector(at)-obj.location).to_track_quat('-Z','Y').to_euler()
def area(label,xyz,at,energy,size,color):
 dat=bpy.data.lights.new(label,'AREA');dat.energy=energy;dat.shape='DISK';dat.size=size;dat.color=color
 obj=bpy.data.objects.new(label,dat);bpy.context.collection.objects.link(obj);obj.location=xyz;aim(obj,at)
bpy.ops.mesh.primitive_plane_add(size=200)
bg=bpy.context.object;bg.data.materials.append(material('Fine charcoal wool',(39,43,47),0,.86))
area('Soft main',(-3.6,-2.4,5),(0,0,0),730,5.7,(1,.94,.84))
area('Top edge',(2.9,3.4,5),(0,0,0),840,4.9,(.80,.90,1))
area('Front fill',(1.2,-1.5,4),(0,0,0),260,4.4,(.92,.95,1))
world=bpy.data.worlds.new('Studio bounce');world.use_nodes=True
world.node_tree.nodes.get('Background').inputs[0].default_value=(.10,.12,.15,1)
world.node_tree.nodes.get('Background').inputs[1].default_value=.25
scene=bpy.context.scene;scene.world=world
camera=bpy.data.cameras.new('Survey');camera.type='ORTHO';camera.ortho_scale=8.12
o=bpy.data.objects.new('Survey',camera);bpy.context.collection.objects.link(o);o.location=(0,-.64,10.5);aim(o,(0,-.05,0));scene.camera=o
scene.render.engine='CYCLES';scene.cycles.samples=28;scene.cycles.use_denoising=False
scene.render.resolution_x=1680;scene.render.resolution_y=1050;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='JPEG';scene.render.image_settings.quality=91
scene.view_settings.view_transform='AgX'
scene.render.filepath=str(out)
bpy.ops.render.render(write_still=True)
