"""Blender 4.3.2 -b -P tools/harbor/pack.py -- FBX_FOLDER OUTPUT.bytes"""
import bpy, hashlib, pathlib, struct, sys
src, dst = map(pathlib.Path, sys.argv[-2:])
hashes = {33:'516a7658583f18a5f747980032f1e326017ca079aef8a481d114b5bd9bccb486',
          64:'7540ba537a0cf66bbd5940ff92b870d078f230d304083a0c5cba776ba0301e5c',
          149:'82058954abe97b3a0c9d021087e5afe27dbd5ecad5cb48e9ee1f09f76b1bb411'}
with dst.open('wb') as stream:
    for key,expected in hashes.items():
        path, = src.rglob(f'HB{key:03}_*.fbx')
        assert hashlib.sha256(path.read_bytes()).hexdigest() == expected
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=str(path))
        triangles=[]
        for obj in bpy.context.scene.objects:
            if obj.type!='MESH': continue
            for face in obj.data.loop_triangles:
                material=obj.data.materials[face.material_index]
                rgb=[round(255*c**(1/2.2)) for c in material.diffuse_color[:3]]
                verts=[]
                for index in reversed(face.vertices):
                    x,y,z=obj.matrix_world @ obj.data.vertices[index].co
                    verts.extend((x,z,y))
                triangles.append(struct.pack('<9fi',*verts,(rgb[0]<<16)+(rgb[1]<<8)+rgb[2]))
        print(key, len(triangles))
        stream.write(struct.pack('<ii',key,len(triangles)))
        stream.writelines(triangles)
