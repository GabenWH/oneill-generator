"""Blender 4.3.2 -b -P tools/harbor/pack.py -- FBX_FOLDER OUTPUT.bytes"""
import bpy, hashlib, pathlib, struct, sys
src, dst = map(pathlib.Path, sys.argv[-2:])
hashes = {122:'2ef87fbc3dfc9574e107ac2bd22916d86d2b5e580b5ecff1611b93fb08c3d6c2',
          117:'acc2ebf54c62e76c800d0ad9901394301d35ea6da9f5891e4be923ab210c0679',
          118:'f0f54a5f251f96b0e289b1ac10b9c3be9e8bea9012149ff247632097fc09cb45',
          1:'67def93787ad5634543c6c73aa31e034915b2c8bfddde6ef5d5bc12fa00d0b0b',
          5:'0142ce32dec1681582c2dbbcc291c15d6bd505bbb9401a650fba87690cc9c467'}
with dst.open('wb') as stream:
    for key,expected in hashes.items():
        path=src/('T01.fbx' if key==1 else 'harbor-streetcar-pantograph.glb') if key<10 else next(src.glob(f'HB{key:03}_*.fbx'))
        assert hashlib.sha256(path.read_bytes()).hexdigest() == expected
        bpy.ops.wm.read_factory_settings(use_empty=True)
        if key==5: bpy.ops.import_scene.gltf(filepath=str(path))
        else: bpy.ops.import_scene.fbx(filepath=str(path))
        triangles=[]
        for obj in bpy.context.scene.objects:
            if obj.type!='MESH': continue
            for face in obj.data.loop_triangles:
                material=obj.data.materials[face.material_index]
                rgb=[round(255*c**(1/2.2)) for c in material.diffuse_color[:3]]
                verts=[]
                for index in (reversed(face.vertices)):
                    x,y,z=obj.matrix_world @ obj.data.vertices[index].co
                    verts.extend((-x,z,-y) if key==5 else (-y,z,x) if key==1 else (x,z,y))
                triangles.append(struct.pack('<9fi',*verts,(rgb[0]<<16)+(rgb[1]<<8)+rgb[2]))
        print(key, len(triangles))
        stream.write(struct.pack('<ii',key,len(triangles)))
        stream.writelines(triangles)
