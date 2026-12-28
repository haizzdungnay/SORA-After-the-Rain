import struct
import tempfile
import unittest
from pathlib import Path

from Tools.extract_ntr_level2_kit import (
    DecodedMesh,
    SubMeshInfo,
    decode_mesh_asset_text,
    parse_material_yaml,
    write_obj,
)


class ExtractNtrLevel2KitTests(unittest.TestCase):
    def _build_synthetic_mesh_yaml(self, float16_normal: bool = False) -> str:
        # 3 vertices: (0,0,0), (1,0,0), (0,1,0)
        # Normal (0,0,1), UV (0,0), (1,0), (0,1)
        verts = [
            ((0.0, 0.0, 0.0), (0.0, 0.0, 1.0), (0.0, 0.0)),
            ((1.0, 0.0, 0.0), (0.0, 0.0, 1.0), (1.0, 0.0)),
            ((0.0, 1.0, 0.0), (0.0, 0.0, 1.0), (0.0, 1.0)),
        ]
        vbytes = bytearray()
        if float16_normal:
            # stride = 40: ch0(f32*3@0), ch1(f16*4@12 dim=52), ch2(f16*4@20), ch4(f16*2@28), ch5(f32*2@32)
            for pos, nrm, uv in verts:
                vbytes += struct.pack("<3f", *pos)
                vbytes += struct.pack("<4e", nrm[0], nrm[1], nrm[2], 1.0)
                vbytes += struct.pack("<4e", 1.0, 0.0, 0.0, 1.0)
                vbytes += struct.pack("<2e", *uv)
                vbytes += struct.pack("<2f", 0.0, 0.0)
            ch_yaml = """    - stream: 0
      offset: 0
      format: 0
      dimension: 3
    - stream: 0
      offset: 12
      format: 1
      dimension: 52
    - stream: 0
      offset: 20
      format: 1
      dimension: 4
    - stream: 0
      offset: 0
      format: 0
      dimension: 0
    - stream: 0
      offset: 28
      format: 1
      dimension: 2
    - stream: 0
      offset: 32
      format: 0
      dimension: 2"""
        else:
            # stride = 56: ch0(f32*3@0), ch1(f32*3@12), ch2(f32*4@24), ch4(f32*2@40), ch5(f32*2@48)
            for pos, nrm, uv in verts:
                vbytes += struct.pack("<3f", *pos)
                vbytes += struct.pack("<3f", *nrm)
                vbytes += struct.pack("<4f", 1.0, 0.0, 0.0, 1.0)
                vbytes += struct.pack("<2f", *uv)
                vbytes += struct.pack("<2f", 0.0, 0.0)
            ch_yaml = """    - stream: 0
      offset: 0
      format: 0
      dimension: 3
    - stream: 0
      offset: 12
      format: 0
      dimension: 3
    - stream: 0
      offset: 24
      format: 0
      dimension: 4
    - stream: 0
      offset: 0
      format: 0
      dimension: 0
    - stream: 0
      offset: 40
      format: 0
      dimension: 2
    - stream: 0
      offset: 48
      format: 0
      dimension: 2"""

        ibytes = struct.pack("<3H", 0, 1, 2)
        return f"""%YAML 1.1
--- !u!43 &4300000
Mesh:
  m_Name: TestMesh
  m_SubMeshes:
  - serializedVersion: 2
    firstByte: 0
    indexCount: 3
    topology: 0
    baseVertex: 0
    firstVertex: 0
    vertexCount: 3
  m_IndexFormat: 0
  m_IndexBuffer: {ibytes.hex()}
  m_VertexData:
    serializedVersion: 3
    m_VertexCount: 3
    m_Channels:
{ch_yaml}
    m_DataSize: {len(vbytes)}
    _typelessdata: {vbytes.hex()}
"""

    def test_decode_float32_and_float16_dimension52_meshes(self):
        for use_f16 in (False, True):
            decoded = decode_mesh_asset_text(self._build_synthetic_mesh_yaml(float16_normal=use_f16))
            self.assertEqual(len(decoded.positions), 3)
            self.assertAlmostEqual(decoded.positions[1][0], 1.0, places=3)
            self.assertAlmostEqual(decoded.normals[0][2], 1.0, places=2)
            self.assertAlmostEqual(decoded.uvs[2][1], 1.0, places=2)
            self.assertEqual(len(decoded.submeshes), 1)
            self.assertEqual(decoded.submeshes[0].indices, (0, 1, 2))

    def test_write_obj_negates_x_and_flips_winding(self):
        with tempfile.TemporaryDirectory() as tmp:
            obj_path = Path(tmp) / "test.obj"
            positions = [(1.0, 2.0, 3.0), (2.0, 2.0, 3.0), (1.0, 4.0, 3.0)]
            normals = [(1.0, 0.0, 0.0), (1.0, 0.0, 0.0), (1.0, 0.0, 0.0)]
            uvs = [(0.0, 0.0), (1.0, 0.0), (0.0, 1.0)]
            groups = [("MatA", [(0, 1, 2)])]
            write_obj(obj_path, positions, normals, uvs, groups)
            text = obj_path.read_text(encoding="utf-8")
            self.assertIn("usemtl MatA", text)
            self.assertIn("v -1.000000 2.000000 3.000000", text)
            self.assertIn("vn -1.000000 0.000000 0.000000", text)
            self.assertIn("f 1/1/1 3/3/3 2/2/2", text)

    def test_parse_material_yaml(self):
        guid_map = {"aaaa": "Texture2D/Wall_A.png", "bbbb": "Texture2D/Wall_N.png", "cccc": "Texture2D/Wall_E.png"}
        mat_text = """%YAML 1.1
Material:
  m_Name: TestMat
  m_ValidKeywords:
  - _EMISSION
  - _ALPHATEST_ON
  stringTagMap:
    RenderType: TransparentCutout
  m_SavedProperties:
    m_TexEnvs:
      _BaseMap:
        m_Texture: {fileID: 2800000, guid: aaaa, type: 3}
      _BumpMap:
        m_Texture: {fileID: 2800000, guid: bbbb, type: 3}
      _EmissionMap:
        m_Texture: {fileID: 2800000, guid: cccc, type: 3}
    m_Floats:
      _AlphaClip: 1
      _Cutoff: 0.45
      _Smoothness: 0.65
      _Cull: 0
    m_Colors:
      _BaseColor: {r: 1, g: 0.9, b: 0.8, a: 1}
      _EmissionColor: {r: 1.5, g: 1.2, b: 0.9, a: 1}
"""
        spec = parse_material_yaml("TestMat", mat_text, guid_map)
        self.assertEqual(spec["base_map"], "Wall_A.png")
        self.assertEqual(spec["bump_map"], "Wall_N.png")
        self.assertEqual(spec["emission_map"], "Wall_E.png")
        self.assertTrue(spec["alpha_clip"])
        self.assertAlmostEqual(spec["cutoff"], 0.45)
        self.assertAlmostEqual(spec["smoothness"], 0.65)
        self.assertEqual(spec["cull"], 0.0)


if __name__ == "__main__":
    unittest.main()
