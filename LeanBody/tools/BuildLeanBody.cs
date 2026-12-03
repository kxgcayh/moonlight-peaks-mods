using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class BuildLeanBody
{
    [Serializable]
    private sealed class Source { public Part[] parts; }

    [Serializable]
    private sealed class UVChannel
    {
        public int channel, dimension;
        public float[] values;
    }

    [Serializable]
    private sealed class Part
    {
        public string name;
        public string fit;
        public float[] positions, normals, uv, weights, poses, colors;
        public int[] triangles, indices, submeshSizes;
        public UVChannel[] extraUVs;
    }

    public static void Build()
    {
        var input = JsonUtility.FromJson<Source>(File.ReadAllText(Path.GetFullPath("body.json")));
        var bodyParts = new[] { "V3Body", "V3Hips", "V3Arm_L", "V3Arm_R", "V3Leg_L", "V3Leg_R" };
        var names = input.parts.Select(part => part.name).ToArray();
        if (names.Length <= bodyParts.Length || names.Distinct().Count() != names.Length ||
            bodyParts.Except(names).Any() || names.Except(bodyParts).Any(name =>
                !name.StartsWith("Outfit__", StringComparison.Ordinal) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
            throw new InvalidDataException("Expected the six body parts and uniquely named outfit meshes.");

        // build.py passes -buildTarget and LEANBODY_TARGET. Unity falls back to macOS when the
        // requested platform's build support isn't installed, so check it got the one asked for.
        var target = EditorUserBuildSettings.activeBuildTarget;
        if (target != BuildTarget.StandaloneOSX && target != BuildTarget.StandaloneWindows64)
            throw new InvalidOperationException($"Unsupported build target {target}.");
        var requested = Environment.GetEnvironmentVariable("LEANBODY_TARGET");
        if (!string.IsNullOrEmpty(requested) && requested != target.ToString())
            throw new InvalidOperationException(
                $"Asked for {requested} but Unity is on {target}. Install that platform's build support in Unity Hub.");

        const string folder = "Assets/LeanBody";
        const string bundleName = "lean-body.bundle";
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets", "LeanBody");

        var skin = input.parts.Where(part => bodyParts.Contains(part.name))
            .SelectMany(part => Enumerable.Range(0, part.positions.Length / 3)
                .Select(i =>
                {
                    var point = ReadVector(part.positions, i);
                    return (Point: point, Fitted: Shape(point, Garment.None),
                        Normal: ReadVector(part.normals, i).normalized);
                })).ToArray();
        var torsoPart = input.parts.Single(part => part.name == "V3Body");
        input.parts = input.parts.Select(part => part.name == "Outfit__GenericCropTop01"
            ? CreateCrewNeckTee(torsoPart, part) : part).ToArray();
        var assets = input.parts.Select(part =>
        {
            string path = $"{folder}/{part.name}.asset";
            var mesh = MakeMesh(part, skin, input.parts);
            var previous = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (previous == null)
                AssetDatabase.CreateAsset(mesh, path);
            else
            {
                EditorUtility.CopySerialized(mesh, previous);
                UnityEngine.Object.DestroyImmediate(mesh);
            }
            return path;
        }).ToArray();
        AssetDatabase.SaveAssets();

        string output = Path.GetFullPath("../Packs");
        Directory.CreateDirectory(output);
        var build = new AssetBundleBuild { assetBundleName = bundleName, assetNames = assets };
        var manifest = BuildPipeline.BuildAssetBundles(output, new[] { build },
            BuildAssetBundleOptions.ChunkBasedCompression, target);
        if (manifest == null)
            throw new InvalidOperationException("The asset bundle build failed.");

        var bundle = AssetBundle.LoadFromFile(Path.Combine(output, bundleName));
        if (bundle == null)
            throw new InvalidOperationException("Could not reopen the body pack.");
        var meshes = bundle.LoadAllAssets<Mesh>();
        if (meshes.Length != input.parts.Length || meshes.Any(mesh =>
            !mesh.isReadable || mesh.bindposes.Length != 203 ||
            !MatchesSource(mesh, input.parts.Single(part => part.name == mesh.name))))
            throw new InvalidDataException("The packed meshes failed validation.");
        Debug.Log($"Validated {meshes.Length} LeanBody meshes for {target}: {string.Join(", ", meshes.Select(mesh => mesh.name))}");
        bundle.Unload(true);
    }

    private static bool MatchesSource(Mesh mesh, Part part)
    {
        var sizes = SubmeshSizes(part);
        if (mesh.vertexCount != part.positions.Length / 3 || mesh.subMeshCount != sizes.Length ||
            !mesh.triangles.SequenceEqual(part.triangles))
            return false;
        for (int i = 0; i < sizes.Length; i++)
            if (mesh.GetIndexCount(i) != sizes[i])
                return false;
        var bindposes = mesh.bindposes;
        for (int bone = 0; bone < bindposes.Length; bone++)
            for (int entry = 0; entry < 16; entry++)
                if (bindposes[bone][entry] != part.poses[bone * 16 + entry])
                    return false;
        return true;
    }

    private enum Garment { None, Pants, Cloak, Top, Bottom, Drape, Overalls, HandAccessory, Bracelet, CrewNeck, Original, Fingerless }

    private static int[] SubmeshSizes(Part part) =>
        part.submeshSizes?.Length > 0 ? part.submeshSizes : new[] { part.triangles.Length };

    private static Mesh MakeMesh(Part part, (Vector3 Point, Vector3 Fitted, Vector3 Normal)[] skin, Part[] parts)
    {
        int count = part.positions.Length / 3;
        var vertices = new Vector3[count];
        var normals = new Vector3[count];
        var uv = new Vector2[count];
        var weights = new BoneWeight[count];
        var poses = new Matrix4x4[203];
        Garment garment = part.name switch
        {
            "Outfit__GenericPants11" => Garment.Pants,
            _ when part.fit == "crewNeck" => Garment.CrewNeck,
            "Outfit__VampireCloakTop01" => Garment.Cloak,
            "Outfit__CustomOveralls" => Garment.Overalls,
            _ when part.fit == "armBand" => Garment.Original,
            _ when part.fit == "fingerless" => Garment.Fingerless,
            _ when part.fit == "original" => Garment.Original,
            _ when part.fit == "hand" => Garment.HandAccessory,
            _ when part.fit == "bracelet" => Garment.Bracelet,
            _ when part.fit == "top" => Garment.Top,
            _ when part.fit == "bottom" => Garment.Bottom,
            _ when part.fit == "drape" => Garment.Drape,
            _ => Garment.None
        };
        var clearance = garment is not (Garment.None or Garment.Original or Garment.Fingerless or Garment.HandAccessory or Garment.Bracelet or Garment.CrewNeck) &&
            part.name != "Outfit__GenericBelt01";
        (Vector3 Left, Vector3 Right) braceletCenters = garment == Garment.Bracelet
            ? BraceletCenters(part.positions) : default;
        for (int i = 0; i < count; i++)
        {
            Vector3 point = ReadVector(part.positions, i);
            Vector3 normal = ReadVector(part.normals, i);
            vertices[i] = Shape(point, garment);
            if (clearance)
                vertices[i] = PreserveClearance(point, vertices[i], skin);
            if (garment == Garment.Bracelet)
            {
                Vector3 center = point.x < 0 ? braceletCenters.Left : braceletCenters.Right;
                bool bodySpace = Mathf.Abs(center.x) > .12f;
                Vector3 wristShift = bodySpace ? Shape(center, Garment.None) - center : Vector3.zero;
                bool markedBracelet = part.name is "Outfit__CustomAccessory07" or "Outfit__CustomAccessory11" or
                    "Outfit__CustomAccessory17";
                if (markedBracelet && bodySpace)
                    wristShift += new Vector3(Mathf.Sign(center.x) * .006f, -.007f, 0f);
                vertices[i] = center + (point - center) * (markedBracelet ? 1.11f : .92f) + wristShift;
            }
            normals[i] = garment == Garment.Original ? normal : ShapeNormal(point, normal, garment);
            uv[i] = new Vector2(part.uv[i * 2], part.uv[i * 2 + 1]);
            int w = i * 4;
            weights[i] = new BoneWeight
            {
                boneIndex0 = part.indices[w], boneIndex1 = part.indices[w + 1],
                boneIndex2 = part.indices[w + 2], boneIndex3 = part.indices[w + 3],
                weight0 = part.weights[w], weight1 = part.weights[w + 1],
                weight2 = part.weights[w + 2], weight3 = part.weights[w + 3]
            };
        }
        for (int i = 0; i < poses.Length; i++)
            for (int j = 0; j < 16; j++)
                poses[i][j] = part.poses[i * 16 + j];

        var sizes = SubmeshSizes(part);
        if (sizes.Sum() != part.triangles.Length || sizes.Any(size => size <= 0 || size % 3 != 0))
            throw new InvalidDataException($"Invalid submesh sizes for {part.name}.");
        var mesh = new Mesh { name = part.name };
        if (count > ushort.MaxValue)
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        if (part.fit == "armBand")
            FitArmBand(part, vertices, parts);
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uv;
        if (part.colors?.Length == count * 4)
            mesh.colors = Enumerable.Range(0, count).Select(i =>
                new Color(part.colors[i * 4], part.colors[i * 4 + 1], part.colors[i * 4 + 2], part.colors[i * 4 + 3])).ToArray();
        foreach (var channel in part.extraUVs ?? Array.Empty<UVChannel>())
            CopyUVChannel(mesh, channel, count);
        mesh.bindposes = poses;
        mesh.boneWeights = weights;
        mesh.subMeshCount = sizes.Length;
        int offset = 0;
        for (int i = 0; i < sizes.Length; i++)
        {
            mesh.SetTriangles(part.triangles, offset, sizes[i], i, false);
            offset += sizes[i];
        }
        if (part.fit == "armBand")
            mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }

    private static void FitArmBand(Part band, Vector3[] vertices, Part[] parts)
    {
        bool sleevedBracelet = band.name == "Outfit__CustomAccessory07";
        bool wrist = sleevedBracelet || band.name == "Outfit__CustomAccessory15";
        float clearance = sleevedBracelet ? .015f : wrist ? .009f : .004f;
        foreach (var side in vertices.Select(v => Mathf.Sign(v.x)).Distinct().ToArray())
        {
            var indices = Enumerable.Range(0, vertices.Length).Where(i => vertices[i].x * side > 0).ToArray();
            var arm = parts.Single(p => p.name == (side > 0 ? "V3Arm_R" : "V3Arm_L"));
            var surfaces = wrist ? new[] { arm, parts.Single(p => p.name == "Outfit__CustomAccessory12") }
                                 : new[] { arm };
            var triangles = surfaces.SelectMany(p => p.triangles.Select(i =>
            {
                var v = ReadVector(p.positions, i);
                return p == arm ? Shape(v, Garment.None) : sleevedBracelet ? Shape(v, Garment.Fingerless) : v;
            })).ToArray();
            // Longitudinal axes of the forearm and upper arm in the source bind pose.
            var axis = (wrist ? new Vector3(side * .748f, -.526f, .405f)
                              : new Vector3(side * .786f, -.608f, -.113f)).normalized;
            var center = BoundsCenter(indices.Select(i => vertices[i]));
            var directions = new Vector3[indices.Length];
            var heights = new float[indices.Length];
            var gaps = new float[indices.Length];
            for (int j = 0; j < indices.Length; j++)
            {
                int i = indices[j];
                heights[j] = Vector3.Dot(vertices[i] - center, axis);
                var radial = vertices[i] - center - heights[j] * axis;
                directions[j] = radial.normalized;
                if (!wrist) vertices[i] += .012f * axis;
                var origin = vertices[i] - radial;
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    float hit = RayTriangleDistance(origin, directions[j], triangles[t], triangles[t+1], triangles[t+2]);
                    if (hit > 0 && hit < .14f)
                        gaps[j] = Mathf.Max(gaps[j], hit + clearance - radial.magnitude);
                }
            }
            // Share clearance across adjacent points so trim retains its raised profile.
            for (int j = 0; j < indices.Length; j++)
            {
                float shift = gaps[j];
                for (int k = 0; k < indices.Length; k++)
                {
                    float distance = .045f * Vector3.Distance(directions[j], directions[k])
                        + Mathf.Abs(heights[j] - heights[k]);
                    shift = Mathf.Max(shift, gaps[k] - .35f * distance);
                }
                vertices[indices[j]] += shift * directions[j];
            }
        }
    }

    private static float RayTriangleDistance(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c)
    {
        var edge = b - a;
        var other = c - a;
        var p = Vector3.Cross(direction, other);
        float determinant = Vector3.Dot(edge, p);
        if (Mathf.Abs(determinant) < 1e-11f) return 0;
        var offset = origin - a;
        var q = Vector3.Cross(offset, edge);
        float u = Vector3.Dot(offset, p) / determinant;
        float v = Vector3.Dot(direction, q) / determinant;
        return u >= 0 && v >= 0 && u + v <= 1 ? Vector3.Dot(other, q) / determinant : 0;
    }

    private static (Vector3 Left, Vector3 Right) BraceletCenters(float[] positions)
    {
        var points = Enumerable.Range(0, positions.Length / 3).Select(i => ReadVector(positions, i)).ToArray();
        if (points.All(point => Mathf.Abs(point.x) < .12f))
        {
            Vector3 center = BoundsCenter(points);
            return (center, center);
        }
        return (BoundsCenter(points.Where(point => point.x < 0)),
                BoundsCenter(points.Where(point => point.x >= 0)));
    }

    private static Vector3 BoundsCenter(IEnumerable<Vector3> points)
    {
        using var iterator = points.GetEnumerator();
        if (!iterator.MoveNext())
            return Vector3.zero;
        var bounds = new Bounds(iterator.Current, Vector3.zero);
        while (iterator.MoveNext())
            bounds.Encapsulate(iterator.Current);
        return bounds.center;
    }

    private static Vector3 PreserveClearance(Vector3 original, Vector3 fitted,
        (Vector3 Point, Vector3 Fitted, Vector3 Normal)[] skin)
    {
        // Near the rest-pose skin, constrain the inward fit using nearby outward-facing samples.
        // Keep hems, necklines, and negative gaps from the source garment's own cut.
        if (original.y < .09f || original.y > .70f || Mathf.Abs(original.x) > .34f)
            return fitted;

        const float radius = .055f;
        Vector3 correction = Vector3.zero;
        float totalWeight = 0f;
        foreach (var sample in skin)
        {
            Vector3 offset = original - sample.Point;
            float distance = offset.sqrMagnitude;
            if (distance >= radius * radius)
                continue;

            float originalGap = Vector3.Dot(offset, sample.Normal);
            if (originalGap < 0f)
                continue;

            float weight = 1f - distance / (radius * radius);
            weight *= weight;
            float fittedGap = Vector3.Dot(fitted - sample.Fitted, sample.Normal);
            float minimumGap = Mathf.Min(originalGap, Mathf.Max(.006f, originalGap * .82f));
            correction += sample.Normal * (weight * Mathf.Max(0f, minimumGap - fittedGap));
            totalWeight += weight;
        }
        if (totalWeight == 0f)
            return fitted;

        return fitted + Vector3.ClampMagnitude(correction / Mathf.Max(totalWeight, .65f), .025f);
    }

    private static void CopyUVChannel(Mesh mesh, UVChannel channel, int count)
    {
        if (channel.dimension < 2 || channel.dimension > 4 || channel.values.Length != count * channel.dimension)
            throw new InvalidDataException($"Invalid UV channel {channel.channel} for {mesh.name}.");
        var vertices = Enumerable.Range(0, count).Select(i => i * channel.dimension);
        var v = channel.values;
        if (channel.dimension == 2)
            mesh.SetUVs(channel.channel, vertices.Select(i => new Vector2(v[i], v[i + 1])).ToList());
        else if (channel.dimension == 3)
            mesh.SetUVs(channel.channel, vertices.Select(i => new Vector3(v[i], v[i + 1], v[i + 2])).ToList());
        else
            mesh.SetUVs(channel.channel, vertices.Select(i => new Vector4(v[i], v[i + 1], v[i + 2], v[i + 3])).ToList());
    }

    private static Vector3 ReadVector(float[] data, int i) =>
        new(data[i * 3], data[i * 3 + 1], data[i * 3 + 2]);

    private static float Ramp(float value, float from, float to) =>
        Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, value));

    private static Vector3 Shape(Vector3 v, Garment garment)
    {
        if (garment == Garment.Fingerless)
        {
            // Shorten the shaft along the forearm bind axis; fade the fit out at the palm.
            float side = Mathf.Sign(v.x);
            var axis = new Vector3(side * .748f, -.526f, .405f).normalized;
            var offset = v - new Vector3(side * .322f, .519f, -.005f);
            float height = Vector3.Dot(offset, axis);
            var radial = offset - height * axis;
            float influence = 1f - Ramp(height, .035f, .080f);
            var shift = axis * (.70f * (.055f - height)) + .08f * radial
                + new Vector3(-side * .003f, .002f, .001f);
            return Mathf.Abs(v.x) > .2f ? v + influence * shift : v;
        }
        if (garment is Garment.Bracelet or Garment.CrewNeck or Garment.Original)
            return v;

        float aboveAnkle = Ramp(v.y, .09f, .20f);
        float belowNeck = 1f - Ramp(v.y, .69f, .73f);
        float torso = 1f - Ramp(Mathf.Abs(v.x), .16f, .30f);
        float awayFromHand = 1f - Ramp(Mathf.Abs(v.x), .31f, .35f);
        float waist = Ramp(v.y, .25f, .42f) * (1f - Ramp(v.y, .45f, .61f));
        float shoulder = Ramp(v.y, .49f, .65f);
        float leg = 1f - Ramp(v.y, .25f, .35f);
        float x = v.x * (1f + aboveAnkle * belowNeck * awayFromHand *
            (.12f * shoulder - .19f * waist * torso));
        float legCenter = Mathf.Sign(v.x) * .088f;
        x = Mathf.Lerp(x, legCenter + (x - legCenter) * .86f, leg * aboveAnkle);
        float depth = aboveAnkle * belowNeck * awayFromHand * (.11f + .07f * waist);
        float y = v.y;
        if (garment == Garment.Pants)
            y += .017f * Ramp(v.y, .26f, .38f);
        else if (garment == Garment.Overalls)
        {
            // Bring the side seams and bib in while retaining the straps and leg openings.
            float bib = Ramp(v.y, .27f, .39f) * (1f - Ramp(v.y, .53f, .65f));
            float front = Ramp(v.z, .035f, .15f);
            x *= 1f - .085f * bib;
            depth += .17f * bib * front;
        }
        else if (garment == Garment.HandAccessory)
        {
            // Follow the exposed forearm; the body profile tapers to identity at the hand.
            float forearm = Ramp(Mathf.Abs(v.x), .15f, .24f);
            x = Mathf.Lerp(v.x, x, forearm);
            depth *= forearm;
        }
        else if (garment is Garment.Top or Garment.Bottom or Garment.Drape)
        {
            // Keep some ease in tops and protect the lower hem of draped garments.
            float fit = garment == Garment.Drape ? .60f * Ramp(v.y, .25f, .43f) :
                garment == Garment.Top ? .64f : .82f;
            x = Mathf.Lerp(v.x, x, fit);
            depth *= fit;
        }

        Vector3 shaped = new(x, y, .045f + (v.z - .045f) * (1f - depth));
        if (garment != Garment.Cloak)
            return shaped;

        float coatFront = Ramp(v.z, -.22f, -.09f);
        float fittedWaist = waist * torso * coatFront;
        shaped.x *= 1f - .07f * fittedWaist;
        shaped.z = .045f + (shaped.z - .045f) * (1f - .05f * fittedWaist);
        return Vector3.Lerp(v, shaped, coatFront);
    }

    private static Vector3 ShapeNormal(Vector3 p, Vector3 n, Garment garment)
    {
        const float step = .0001f;
        Vector3 origin = Shape(p, garment);
        Vector3 dx = Shape(p + Vector3.right * step, garment) - origin;
        Vector3 dy = Shape(p + Vector3.up * step, garment) - origin;
        Vector3 dz = Shape(p + Vector3.forward * step, garment) - origin;
        return (n.x * Vector3.Cross(dy, dz) + n.y * Vector3.Cross(dz, dx) +
                n.z * Vector3.Cross(dx, dy)).normalized;
    }
}
