"""Original fictional 7DTD art prop. All coordinates are arbitrary preview units.

Run: blender -b -t 4 -P source/Art/build_seax.py -- /path/to/art-stage
Writes editable Blender scene, normalized Unity mesh, transparent icon, and large preview.
"""
import math
import pathlib
import struct
import sys
from collections import defaultdict
import bpy
from mathutils import Vector

out = pathlib.Path(sys.argv[sys.argv.index('--') + 1]).resolve()
out.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
bpy.context.preferences.filepaths.save_version = 0

def srgb(x):
    x /= 255
    return x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4

palette = [
    ('Blackened pewter', (79, 85, 92), .58, .65, .7),
    ('Polished wear bands', (157, 167, 174), .72, .44, .45),
    ('Iron blue', (53, 62, 71), .51, .60, .8),
    ('Pitted oxide', (92, 79, 72), .29, .74, .95),
    ('Dark leather grip', (44, 34, 30), .03, .85, .82),
    ('Leather fold highlights', (85, 66, 51), .05, .68, .8),
    ('Rivet and pommel', (125, 113, 92), .54, .64, .7),
    ('Dark spine scars', (47, 44, 43), .32, .67, .75)
]
materials = []
for name, color, metallic, rough, wear in palette:
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.diffuse_color = tuple(srgb(c) for c in color) + (1,)
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    surface = nodes.get('Principled BSDF')
    surface.inputs['Base Color'].default_value = mat.diffuse_color
    surface.inputs['Metallic'].default_value = metallic
    surface.inputs['Roughness'].default_value = rough
    tex = nodes.new('ShaderNodeTexNoise')
    tex.inputs['Scale'].default_value = 98
    tex.inputs['Detail'].default_value = 3
    coord = nodes.new('ShaderNodeTexCoord')
    links.new(coord.outputs['Object'], tex.inputs['Vector'])
    mul = nodes.new('ShaderNodeMixRGB')
    mul.blend_type = 'MULTIPLY'
    mul.inputs[0].default_value = wear * .64
    mul.inputs[1].default_value = mat.diffuse_color
    links.new(tex.outputs['Fac'], mul.inputs[2])
    links.new(mul.outputs[0], surface.inputs['Base Color'])
    bump = nodes.new('ShaderNodeBump')
    bump.inputs['Distance'].default_value = .0019
    bump.inputs['Strength'].default_value = wear * .21
    links.new(tex.outputs['Fac'], bump.inputs['Height'])
    links.new(bump.outputs['Normal'], surface.inputs['Normal'])
    materials.append(mat)

props = []
def prop(name, points, faces, surface):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(points, [], faces)
    mesh.validate()
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    scene.collection.objects.link(obj)
    for mat in materials:
        mesh.materials.append(mat)
    for i, face in enumerate(mesh.polygons):
        face.material_index = surface if isinstance(surface, int) else surface[i]
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    props.append(obj)
    return obj

def rings(name, points, indices):
    k = len(points[0])
    verts = [p for ring in points for p in ring]
    faces = [tuple(reversed(range(k)))]
    mids = [indices[0]]
    for j in range(len(points) - 1):
        for i in range(k):
            a, b = j*k + i, j*k + (i+1)%k
            faces.append((a, b, b+k, a+k))
            mids.append(indices[i])
    faces.append(tuple(range(len(verts)-k, len(verts))))
    mids.append(indices[0])
    return prop(name, verts, faces, mids)

# Angular, asymmetrical silhouette with intentionally graphic worn planes.
# Each row is an art cross-section, not a functional specification.
profile = [
    (.112,-.051,.052,.016), (.154,-.059,.078,.020),
    (.257,-.072,.088,.019), (.355,-.069,.087,.018),
    (.386,-.064,.086,.017), (.481,-.072,.081,.017),
    (.513,-.073,.079,.016), (.606,-.060,.024,.011),
    (.655,-.044,-.006,.007), (.691,-.031,-.027,.002)
]
blade_rings = []
for i, (z, edge, back, face) in enumerate(profile):
    span = back-edge
    ridge = edge+span*.40
    inner = back-span*.22
    rust = 1+.06*math.sin(i*2.4)
    blade_rings.append([
        (edge,.0017,z),(ridge,-face*.90,z),(inner,-face*rust,z),
        (back,-face*.51,z),(back,face*.48,z),(inner,face,z),
        (ridge,face*.84,z),(edge,-.0017,z)])
rings('A – blackened asymmetric blade planes',blade_rings,[1,0,2,0,2,0,1,1])

def oval(z, center, radii, skew=0., n=10):
    return [(center+math.cos(t)*radii[0], math.sin(t)*radii[1],
             z+skew*math.cos(t)) for t in (2*math.pi*i/n for i in range(n))]
grip = [
    (-.344,-.009,.043,.033), (-.326,-.008,.048,.032),
    (-.282,-.008,.047,.032), (-.16,-.013,.042,.030),
    (-.085,-.012,.044,.032), (.028,-.006,.039,.030),
    (.127,0,.042,.030), (.149,0,.043,.031)
]
rings('B – wrapped leather foundation', [oval(z,c,(x,y)) for z,c,x,y in grip], [4]*10)
for i in range(8):
    z=-.304+i*.053
    u=((i*37)%9-4)*.0007
    xx=.045+abs(z+.13)*.026
    yy=.032+abs(z+.05)*.013
    rings('Wrap %02d – broad folded band' % i, [
        oval(z+u,-.007,(xx*.92,yy*.88),-.016),
        oval(z+.007+u,-.007,(xx*1.03,yy*1.05),-.016),
        oval(z+.038+u,-.008,(xx,yy),-.016),
        oval(z+.048+u,-.008,(xx*.91,yy*.88),-.016)],
        [5 if (j+i)%5==2 else 4 for j in range(10)])
rings('C – scorched asymmetric collar', [
    oval(.101,0,(.044,.031)),oval(.106,-.003,(.054,.036),.009),
    oval(.129,-.002,(.051,.035),.009),oval(.136,0,(.044,.030))],
    [3,2,3,6,3,2,3,3,6,3])
rings('D – worn end cap', [
    oval(-.352,-.012,(.038,.028),-.008),
    oval(-.339,-.010,(.049,.035),-.008),
    oval(-.318,-.010,(.049,.036),-.008),
    oval(-.309,-.008,(.048,.033),-.008)],[2,3,6,3,3,6,3,2,3,3])

# An irregular oxidized, game-readability stripe. Its coordinates are art-space
# shading decals and are not physical cuts or stamped logos.
def front(x,z):
    j = next(j for j in range(len(profile)-1) if profile[j][0] <= z <= profile[j+1][0])
    a,b = profile[j],profile[j+1]
    t = (z-a[0])/(b[0]-a[0])
    ea,ba,fa = [a[k]+(b[k]-a[k])*t for k in (1,2,3)]
    u=(x-ea)/(ba-ea)
    if u <= .40: dep=fa*.90
    elif u < .78: dep=fa*(.91+(u-.40)*.09/.38)
    else: dep=fa*(1-(u-.78)*.49/.22)
    return -dep-.0019

def stamp(name, points, mat):
    for sign in (-1,1):
        prop(name,[(x,front(x,z)*(-sign),z) for x,z in points],
                 [tuple(range(len(points)))] if sign < 0 else [tuple(reversed(range(len(points))))],mat)

for i,(x,z,w,l) in enumerate([
    (.034,.188,.026,.075),(.045,.272,.021,.050),(.027,.369,.036,.126),(.024,.512,.027,.052)]):
    stamp('Weathered oxide graphic %d'%i,[(x-w*.31,z),(x+w*.19,z+.007),(x+w*.27,z+l*.35),
          (x+w*.09,z+l*.73),(x-w*.21,z+l*.57)],3 if i%2==0 else 7)
for i,(x,z) in enumerate([(-.016,.362),(-.006,.426),(.002,.484),(.015,.530)]):
    stamp('Fine reflected scratch %d'%i,[(x-.004,z),(x-.001,z+.002),(x+.014,z+.029),(x+.011,z+.025)],1)

# Compact custom game mesh with per-face normals and UVs. Pivot remains at the
# authored grip origin (0,0,0). Unity's pose mapping is (Blender X,Z,Y).
vertices = []
chunks = defaultdict(list)
for o in props:
    m = o.data
    m.calc_loop_triangles()
    for face in m.loop_triangles:
        ids=[]
        for li in face.loops:
            xyz=m.vertices[m.loops[li].vertex_index].co
            n=m.corner_normals[li].vector
            ids.append(len(vertices))
            vertices.append((xyz.x,xyz.z,xyz.y,n.x,n.z,n.y,xyz.x*5+xyz.y*.8,xyz.z*3.6))
        chunks[face.material_index].extend((ids[0],ids[2],ids[1]))
assert len(vertices)<4096
assert all(len(chunks[i])>0 for i in range(len(materials)))
with (out/'Seax.mse').open('wb') as f:
    f.write(struct.pack('<4sii',b'MSE1',len(vertices),len(materials)))
    for v in vertices:
        f.write(struct.pack('<8f',*v))
    for i, (_, c, metal, rough, _) in enumerate(palette):
        idx=chunks[i]
        f.write(struct.pack('<3Bffi',*c,metal,rough,len(idx)))
        f.write(struct.pack('<%dH'%len(idx),*idx))

# Lighting and camera are preview-only. No scene hooks or game materials read this data.
def target(obj,p):
    obj.rotation_euler=(Vector(p)-obj.location).to_track_quat('-Z','Y').to_euler()
def light(name,pos,color,power,size,p):
    d=bpy.data.lights.new(name,'AREA');d.color=color;d.energy=power;d.shape='DISK';d.size=size
    o=bpy.data.objects.new(name,d);scene.collection.objects.link(o);o.location=pos;target(o,p)
world=bpy.data.worlds.new('Fictional wasteland backdrop')
world.use_nodes=True
world.node_tree.nodes.get('Background').inputs[0].default_value=(.27,.35,.48,1)
world.node_tree.nodes.get('Background').inputs[1].default_value=.42
scene.world=world
aim=(.005,0,.170)
light('Cool softbox',(-.5,-.47,.91),(.89,.94,1),36,1.1,aim)
light('Warm rim',(.52,.37,.48),(1,.73,.48),43,.68,aim)
light('Soft front fill',(.19,-.72,.09),(.77,.88,1),23,.8,aim)
c = bpy.data.cameras.new('Three-quarter icon')
cam = bpy.data.objects.new('Three-quarter icon',c)
scene.collection.objects.link(cam);scene.camera=cam
cam.location=(.34,-1.9,.57);target(cam,aim)
cam.rotation_euler.rotate_axis('Z',math.radians(-38))
c.type='ORTHO';c.ortho_scale=1.22
scene.render.engine='CYCLES'
scene.cycles.samples=28
scene.cycles.use_denoising=False
scene.view_settings.view_transform='AgX'
scene.render.film_transparent=True
scene.render.image_settings.file_format='PNG'
scene.render.image_settings.color_mode='RGBA'
scene.render.resolution_x=scene.render.resolution_y=768
scene.render.resolution_percentage=100
scene.render.filepath=str(out/'Seax-preview.png')
bpy.ops.object.select_all(action='DESELECT')
props[0].select_set(True)
bpy.context.view_layer.objects.active=props[0]
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Seax.blend'), compress=True)
bpy.ops.render.render(write_still=True)
print('Seax produced',len(vertices)//3,'triangles with',len(materials),'materials.')
