using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HairstyleLoader;

internal sealed class HairRigModifier : MonoBehaviour, ICustomizationModifier
{
    public string StyleName = "";
    // Unity copies only simple fields when the game clones the prefab, so look settings up by style key.
    internal static readonly Dictionary<string, RigSettings> SettingsByStyle = new();
    public string StyleKey = "";
    private RigSettings Settings = new();
    private CustomizationTarget? target;
    private bool bound;

    public void Setup(CustomizationTarget target) => this.target = target;

    public void Apply()
    {
        if (bound)
            return;
        Settings = SettingsByStyle.TryGetValue(StyleKey, out var settings) ? settings : new RigSettings();
        if (target == null || target.Customizer == null)
        {
            ReportStatic("the customization target or customizer was unavailable");
            return;
        }

        var body = target.Customizer.GetComponent<BodyViewAsset>();
        var source = body == null ? null : body.RootSkinnedMeshRenderer;
        if (source == null || source.sharedMesh == null)
        {
            ReportStatic("the body rig renderer or its mesh was unavailable");
            return;
        }

        Transform[] bones = source.bones;
        Matrix4x4[] bindPoses = source.sharedMesh.bindposes;
        int head = Array.FindIndex(bones, bone => bone != null && bone.name == "head.x");
        if (head < 0)
        {
            ReportStatic("the body rig had no head.x bone");
            return;
        }
        if (bindPoses.Length != bones.Length)
        {
            ReportStatic($"the body rig had {bones.Length} bones and {bindPoses.Length} bind poses");
            return;
        }

        int neck = Array.FindIndex(bones, bone => bone != null && bone.name == "neck.x");
        int chest = Array.FindIndex(bones, bone => bone != null && bone.name == "spine_03.x");
        neck = neck < 0 ? head : neck;
        chest = chest < 0 ? neck : chest;

        // The idle animations sway these rig chains; native long hair is skinned to them.
        int[]? left = Settings.sway ? FindChain(bones, ".l") : null;
        int[]? right = Settings.sway ? FindChain(bones, ".r") : null;
        int[]? chainsFound = left != null && right != null ? left.Concat(right).ToArray() : null;

        int count = 0;
        foreach (var filter in GetComponentsInChildren<MeshFilter>(true))
        {
            var renderer = filter.GetComponent<MeshRenderer>();
            if (filter.sharedMesh == null || renderer == null || !renderer.enabled)
                continue;
            Bind(filter, renderer, source, bones, bindPoses, head, neck, chest, left, right);
            count++;
        }
        if (count == 0)
        {
            ReportStatic("there were no enabled mesh renderers to bind");
            return;
        }
        bound = true;
        WardrobeRegistration.ReportRig(StyleName,
            $"bound {count} meshes (head={bones[head].name}, neck={bones[neck].name}, upper spine={bones[chest].name}, " +
            (chainsFound != null ? "sway=hair_ponytail chains)" :
                !Settings.sway ? "sway off in pack.json)" : "no hair_ponytail chains, so no sway)") +
            $"; rest heights head={RestHeight(source, bindPoses, head):F3}, neck={RestHeight(source, bindPoses, neck):F3}, " +
            $"upper spine={RestHeight(source, bindPoses, chest):F3}.",
            warning: false);
    }

    // A bone's rest height in this hairstyle's own space, where hair.mesh vertices live.
    private float RestHeight(SkinnedMeshRenderer source, Matrix4x4[] bindPoses, int bone)
    {
        Vector3 body = bindPoses[bone].inverse.MultiplyPoint3x4(Vector3.zero);
        return transform.InverseTransformPoint(source.transform.TransformPoint(body)).y;
    }

    private void ReportStatic(string reason) =>
        WardrobeRegistration.ReportRig(StyleName, $"using static hair because {reason}.", warning: true);

    public void Remove()
    {
        // This binding belongs to the view instance and remains valid while it is hidden or reapplied.
    }

    // Lower chain segments (bones 3 to 5) hang from the back of the crown to the shoulders.
    private static int[]? FindChain(Transform[] bones, string side)
    {
        var chain = new[] { "hair_ponytail_3", "hair_ponytail_4", "hair_ponytail_5" }
            .Select(name => Array.FindIndex(bones, bone => bone != null && bone.name == name + side)).ToArray();
        return chain.All(index => index >= 0) ? chain : null;
    }

    private void Bind(MeshFilter filter, MeshRenderer renderer, SkinnedMeshRenderer source,
        Transform[] bones, Matrix4x4[] poses, int head, int neck, int chest, int[]? left, int[]? right)
    {
        // The native customization view resets its root before applying modifiers.
        // Convert from hair mesh space to the body mesh space used by the native bind poses.
        Matrix4x4 hairToBody = source.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
        var mesh = Instantiate(filter.sharedMesh);

        var used = new List<int> { head, neck, chest };
        var pose = new List<Matrix4x4> { poses[head] * hairToBody, poses[neck] * hairToBody, poses[chest] * hairToBody };
        bool sway = left != null && right != null;
        var chainY = new float[2, 3];
        var chainX = new float[2];
        float chainZ = 0f;
        if (sway)
        {
            // Body-mesh bind poses are only reliable for bones the body mesh uses, so take each hair bone's
            // rest pose relative to the head from the current skeleton.
            Matrix4x4 headRestToWorld = bones[head].localToWorldMatrix * poses[head];
            Matrix4x4 worldToHeadRest = headRestToWorld.inverse;
            for (int side = 0; side < 2; side++)
            {
                int[] chain = side == 0 ? left! : right!;
                for (int k = 0; k < 3; k++)
                {
                    Transform bone = bones[chain[k]];
                    used.Add(chain[k]);
                    pose.Add(bone.worldToLocalMatrix * headRestToWorld * hairToBody);
                    Vector3 rest = worldToHeadRest.MultiplyPoint3x4(bone.position);
                    chainY[side, k] = rest.y;
                    if (k == 0)
                        chainX[side] = rest.x;
                    chainZ += rest.z / 6f;
                }
            }
        }
        mesh.bindposes = pose.ToArray();
        // Where hair hands over from head to neck to upper back, measured from this skeleton's rest pose.
        // The offsets reproduce the original fixed heights on the player (head 0.745, neck 0.693, spine 0.552).
        float headY = RestHeight(source, poses, head), neckY = RestHeight(source, poses, neck);
        float chestY = RestHeight(source, poses, chest);
        float neckTop = headY + .295f, neckBottom = neckY - .023f;
        float backTop = neckY + .177f, backBottom = chestY + .038f;
        float headX = poses[head].inverse.MultiplyPoint3x4(Vector3.zero).x;
        float headZ = poses[head].inverse.MultiplyPoint3x4(Vector3.zero).z;

        Vector3[] vertices = mesh.vertices;
        var weights = new BoneWeight[vertices.Length];
        var influence = new List<(int bone, float weight)>(9);
        for (int i = 0; i < vertices.Length; i++)
        {
            float height = transform.InverseTransformPoint(filter.transform.TransformPoint(vertices[i])).y;
            float belowHead = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(neckTop, neckBottom, height));
            float shoulder = .38f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(backTop, backBottom, height));

            influence.Clear();
            float swing = 0f;
            if (sway)
            {
                Vector3 p = hairToBody.MultiplyPoint3x4(vertices[i]);
                // Locks start to follow the chain just above its upper joint; full below it.
                float start = chainY[0, 0] + Settings.swayStart;
                float hang = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, start - .25f, p.y));
                // Hair at the back follows fully; face-framing locks at the front follow less.
                float back = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(headZ + .15f, chainZ, p.z));
                swing = hang * Mathf.Lerp(Settings.frontLocks, 1f, back) * Settings.swayAmount;
                float toLeft = Mathf.Clamp01(.5f + (p.x - headX) / .16f * Mathf.Sign(chainX[0] - headX));
                for (int side = 0; side < 2; side++)
                {
                    float sideWeight = swing * (side == 0 ? toLeft : 1f - toLeft);
                    if (sideWeight <= 0f)
                        continue;
                    int k = p.y >= chainY[side, 1] ? 0 : 1;
                    float t = Mathf.Clamp01(Mathf.InverseLerp(chainY[side, k], chainY[side, k + 1], p.y));
                    int baseIndex = 3 + side * 3;
                    influence.Add((baseIndex + k, sideWeight * (1f - t)));
                    influence.Add((baseIndex + k + 1, sideWeight * t));
                }
            }
            float rigid = 1f - swing;
            influence.Add((0, rigid * (1f - belowHead)));
            influence.Add((1, rigid * belowHead * (1f - shoulder)));
            influence.Add((2, rigid * belowHead * shoulder));
            weights[i] = TopFour(influence);
        }
        mesh.boneWeights = weights;
        var child = new GameObject("Animated hair");
        child.transform.SetParent(filter.transform, false);
        var skinned = child.AddComponent<SkinnedMeshRenderer>();
        skinned.sharedMesh = mesh;
        skinned.sharedMaterials = renderer.sharedMaterials;
        skinned.bones = used.Select(index => bones[index]).ToArray();
        skinned.rootBone = source.rootBone;
        skinned.updateWhenOffscreen = true;
        var block = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block);
        skinned.SetPropertyBlock(block);
        renderer.enabled = false;
        (GetComponent<MeshPackResources>() ?? gameObject.AddComponent<MeshPackResources>()).Meshes.Add(mesh);
    }

    private static BoneWeight TopFour(List<(int bone, float weight)> influence)
    {
        influence.Sort((a, b) => b.weight.CompareTo(a.weight));
        float total = 0f;
        for (int i = 0; i < 4 && i < influence.Count; i++)
            total += influence[i].weight;
        if (total <= 0f)
            return new BoneWeight { boneIndex0 = 0, weight0 = 1f };
        (int bone, float weight) Get(int i) => i < influence.Count ? (influence[i].bone, influence[i].weight / total) : (0, 0f);
        var (b0, w0) = Get(0); var (b1, w1) = Get(1); var (b2, w2) = Get(2); var (b3, w3) = Get(3);
        return new BoneWeight
        {
            boneIndex0 = b0, weight0 = w0, boneIndex1 = b1, weight1 = w1,
            boneIndex2 = b2, weight2 = w2, boneIndex3 = b3, weight3 = w3
        };
    }
}
