using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Floppa
{
    internal class ObjSubmesh
    {
        public string Material;
        public string DiffuseTexture;
        public string AlphaTexture;
        public bool DoubleSided;
        public readonly List<int> Triangles = new List<int>();
    }

    internal class ObjModel
    {
        public Mesh Mesh;
        public List<ObjSubmesh> Submeshes = new List<ObjSubmesh>();
    }

    internal static class ObjLoader
    {
        public static ObjModel Load(string objPath)
        {
            var dir = Path.GetDirectoryName(objPath);
            var materials = LoadMaterials(dir);

            var positions = new List<Vector3>();
            var uvs = new List<Vector2>();
            var outVerts = new List<Vector3>();
            var outUvs = new List<Vector2>();
            var model = new ObjModel();
            ObjSubmesh current = null;

            foreach (var raw in File.ReadAllLines(objPath))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var p = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);

                switch (p[0])
                {
                    case "v":
                        float x = F(p[1]), y = F(p[2]), z = F(p[3]);
                        // Blender to unity axes with the face pointing forward
                        positions.Add(new Vector3(z, y + 1f, x));
                        break;
                    case "vt":
                        uvs.Add(new Vector2(F(p[1]), F(p[2])));
                        break;
                    case "usemtl":
                        var name = p.Length > 1 ? p[1] : "default";
                        current = model.Submeshes.Find(s => s.Material == name);
                        if (current == null)
                        {
                            current = new ObjSubmesh { Material = name };
                            if (materials.TryGetValue(name, out var m))
                            {
                                current.DiffuseTexture = m.DiffuseTexture;
                                current.AlphaTexture = m.AlphaTexture;
                                // Ears are double sided
                                current.DoubleSided = m.AlphaTexture != null;
                            }
                            model.Submeshes.Add(current);
                        }
                        break;
                    case "f":
                        if (current == null)
                        {
                            current = new ObjSubmesh { Material = "default" };
                            model.Submeshes.Add(current);
                        }
                        var corner = new int[p.Length - 1];
                        for (int i = 1; i < p.Length; i++)
                        {
                            var idx = p[i].Split('/');
                            int vi = Index(idx[0], positions.Count);
                            int ti = idx.Length > 1 && idx[1].Length > 0 ? Index(idx[1], uvs.Count) : -1;
                            outVerts.Add(positions[vi]);
                            outUvs.Add(ti >= 0 ? uvs[ti] : Vector2.zero);
                            corner[i - 1] = outVerts.Count - 1;
                        }
                        // Reversed winding for the axis flip
                        for (int i = 1; i + 1 < corner.Length; i++)
                        {
                            current.Triangles.Add(corner[0]);
                            current.Triangles.Add(corner[i + 1]);
                            current.Triangles.Add(corner[i]);
                        }
                        break;
                }
            }

            // Back faces get their own vertices
            foreach (var sm in model.Submeshes)
            {
                if (!sm.DoubleSided) continue;
                int count = sm.Triangles.Count;
                var map = new Dictionary<int, int>();
                for (int i = 0; i < count; i += 3)
                {
                    int a = Dup(sm.Triangles[i], map, outVerts, outUvs);
                    int b = Dup(sm.Triangles[i + 1], map, outVerts, outUvs);
                    int c = Dup(sm.Triangles[i + 2], map, outVerts, outUvs);
                    sm.Triangles.Add(a);
                    sm.Triangles.Add(c);
                    sm.Triangles.Add(b);
                }
            }

            var mesh = new Mesh { name = "FloppaCube" };
            mesh.SetVertices(outVerts);
            mesh.SetUVs(0, outUvs);
            mesh.subMeshCount = model.Submeshes.Count;
            for (int i = 0; i < model.Submeshes.Count; i++)
                mesh.SetTriangles(model.Submeshes[i].Triangles, i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            model.Mesh = mesh;
            return model;
        }

        private static int Dup(int i, Dictionary<int, int> map, List<Vector3> v, List<Vector2> uv)
        {
            if (map.TryGetValue(i, out var j)) return j;
            v.Add(v[i]);
            uv.Add(uv[i]);
            j = v.Count - 1;
            map[i] = j;
            return j;
        }

        private class MtlInfo
        {
            public string DiffuseTexture;
            public string AlphaTexture;
        }

        private static Dictionary<string, MtlInfo> LoadMaterials(string dir)
        {
            var result = new Dictionary<string, MtlInfo>();
            foreach (var mtlPath in Directory.GetFiles(dir, "*.mtl"))
            {
                MtlInfo cur = null;
                foreach (var raw in File.ReadAllLines(mtlPath))
                {
                    var line = raw.Trim();
                    if (line.StartsWith("newmtl "))
                    {
                        cur = new MtlInfo();
                        result[line.Substring(7).Trim()] = cur;
                    }
                    else if (cur != null && line.StartsWith("map_Kd "))
                        cur.DiffuseTexture = line.Substring(7).Trim();
                    else if (cur != null && line.StartsWith("map_d "))
                        cur.AlphaTexture = line.Substring(6).Trim();
                }
            }
            return result;
        }

        private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        private static int Index(string s, int count)
        {
            int i = int.Parse(s, CultureInfo.InvariantCulture);
            return i < 0 ? count + i : i - 1;
        }
    }
}
