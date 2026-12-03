using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

public static partial class BuildLeanBody
{
    private sealed class TeeVertex
    {
        public Vector3 Position;
        public Vector3 Normal;
        public Dictionary<int, float> Weights;
    }

    private static Part CreateCrewNeckTee(Part torso, Part originalTop)
    {
        var source = Enumerable.Range(0, torso.positions.Length / 3)
            .Select(i => ReadTeeVertex(torso, originalTop, i)).ToArray();
        var atlas = Enumerable.Range(0, originalTop.positions.Length / 3)
            .Select(i => (Point: ReadVector(originalTop.positions, i),
                Uv: new Vector2(originalTop.uv[i * 2], originalTop.uv[i * 2 + 1]))).ToArray();
        var front = atlas.Where(v => v.Uv.x < .54f && v.Uv.y < .38f).ToArray();
        var back = atlas.Where(v => v.Uv.x < .41f && v.Uv.y > .70f).ToArray();
        if (front.Length < 4 || back.Length < 4)
            throw new InvalidDataException("Crop-top texture panels do not match the inspected asset.");

        var positions = new List<float>();
        var normals = new List<float>();
        var uv = new List<float>();
        var indices = new List<int>();
        var weights = new List<float>();
        var triangles = new List<int>();
        for (int t = 0; t < torso.triangles.Length; t += 3)
        {
            var a = source[torso.triangles[t]];
            var b = source[torso.triangles[t + 1]];
            var c = source[torso.triangles[t + 2]];
            Vector3 center = (a.Position + b.Position + c.Position) / 3f;
            Vector3 face = Vector3.Cross(b.Position - a.Position, c.Position - a.Position).normalized;

            // Leave the arm sockets open where the game's separate arm meshes begin.
            if (Mathf.Abs(center.x) > .108f && center.y > .596f && Mathf.Abs(face.x) > .67f)
                continue;

            var panel = ClipTee(new[] { a, b, c }, v => v.y - .421f);
            panel = ClipTee(panel, v => CrewNeckHeight(v) - v.y);
            panel = ClipTee(panel, v => ArmholeClearance(v) - Mathf.Abs(v.x));
            var chart = center.z > .028f ? front : back;
            for (int j = 1; j + 1 < panel.Count; j++)
            {
                if (Vector3.Cross(panel[j].Position - panel[0].Position,
                        panel[j + 1].Position - panel[0].Position).sqrMagnitude < 1e-14f)
                    continue;
                AddCorner(panel[0], chart);
                AddCorner(panel[j], chart);
                AddCorner(panel[j + 1], chart);
            }
        }

        if (triangles.Count == 0)
            throw new InvalidDataException("No triangles were generated for the crew-neck tee.");

        return new Part
        {
            name = originalTop.name, fit = "crewNeck", positions = positions.ToArray(),
            normals = normals.ToArray(), uv = uv.ToArray(), triangles = triangles.ToArray(),
            indices = indices.ToArray(), weights = weights.ToArray(), poses = originalTop.poses,
        };

        void AddCorner(TeeVertex corner, (Vector3 Point, Vector2 Uv)[] chart)
        {
            Vector3 point = corner.Position;
            Vector3 fitted = Shape(point, Garment.None);
            Vector3 outward = new(fitted.x, 0f, fitted.z - .036f);
            float hem = 1f - Ramp(point.y, .421f, .47f);
            float shoulder = Ramp(point.y, .62f, .72f);
            fitted += outward.normalized * (.018f + .006f * hem) + Vector3.up * (.008f * shoulder);
            triangles.Add(positions.Count / 3);
            positions.AddRange(new[] { fitted.x, fitted.y, fitted.z });
            var normal = ShapeNormal(point, corner.Normal, Garment.None);
            normals.AddRange(new[] { normal.x, normal.y, normal.z });

            var nearest = chart.OrderBy(sample => (sample.Point - point).sqrMagnitude).Take(4);
            Vector2 mapped = Vector2.zero;
            float denominator = 0f;
            foreach (var sample in nearest)
            {
                float amount = 1f / Mathf.Max((sample.Point - point).sqrMagnitude, .000001f);
                mapped += sample.Uv * amount;
                denominator += amount;
            }
            uv.Add(mapped.x / denominator);
            uv.Add(mapped.y / denominator);

            var strongest = corner.Weights.OrderByDescending(pair => pair.Value).Take(4).ToArray();
            float sum = strongest.Sum(pair => pair.Value);
            for (int i = 0; i < 4; i++)
            {
                indices.Add(i < strongest.Length ? strongest[i].Key : 0);
                weights.Add(i < strongest.Length ? strongest[i].Value / sum : 0);
            }
        }
    }

    private static float CrewNeckHeight(Vector3 point)
    {
        float back = Ramp(-point.z, -.035f, .036f);
        float shoulder = Ramp(Mathf.Abs(point.x), .025f, .105f);
        return .704f + .020f * back + .024f * shoulder;
    }

    private static float ArmholeClearance(Vector3 point)
    {
        float height = Ramp(point.y, .553f, .583f) * (1f - Ramp(point.y, .659f, .697f));
        float backOfSocket = 1f - Ramp(Mathf.Abs(point.z + .018f), .043f, .078f);
        return Mathf.Lerp(.24f, .103f, height * backOfSocket);
    }

    private static TeeVertex ReadTeeVertex(Part torso, Part top, int i)
    {
        var weights = new Dictionary<int, float>();
        for (int slot = i * 4; slot < i * 4 + 4; slot++)
        {
            float value = torso.weights[slot];
            if (value <= 0f)
                continue;
            int bone = torso.indices[slot];
            for (int k = bone * 16; k < bone * 16 + 16; k++)
                if (Mathf.Abs(torso.poses[k] - top.poses[k]) > .001f)
                    throw new InvalidDataException($"Crew-neck tee cannot reuse torso weights on bone {bone}.");
            weights[bone] = weights.GetValueOrDefault(bone) + value;
        }
        return new TeeVertex
        {
            Position = ReadVector(torso.positions, i), Normal = ReadVector(torso.normals, i), Weights = weights
        };
    }

    private static List<TeeVertex> ClipTee(IReadOnlyList<TeeVertex> polygon, Func<Vector3, float> distance)
    {
        var result = new List<TeeVertex>();
        for (int i = 0; i < polygon.Count; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Count];
            float da = distance(a.Position), db = distance(b.Position);
            if (da >= 0f)
                result.Add(a);
            if ((da >= 0f) == (db >= 0f))
                continue;

            float t = da / (da - db);
            var weights = new Dictionary<int, float>();
            foreach (var pair in a.Weights)
                weights[pair.Key] = pair.Value * (1f - t);
            foreach (var pair in b.Weights)
                weights[pair.Key] = weights.GetValueOrDefault(pair.Key) + pair.Value * t;
            result.Add(new TeeVertex
            {
                Position = Vector3.Lerp(a.Position, b.Position, t),
                Normal = Vector3.Lerp(a.Normal, b.Normal, t).normalized,
                Weights = weights
            });
        }
        return result;
    }
}
