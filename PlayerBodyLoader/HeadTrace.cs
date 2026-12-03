using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlayerBodyLoader;

internal sealed class HeadTrace
{
    private readonly Action<string> log;
    private readonly Dictionary<BodyViewAsset, string> lastState = new();

    internal HeadTrace(Action<string> log) => this.log = log;

    internal void Observe(BodyViewAsset body, string stage, SkinnedMeshRenderer[]? renderers = null)
    {
        renderers ??= body.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        SkinnedMeshRenderer? head = null;
        bool humanoid = false;
        string leftEye = "missing";
        string rightEye = "missing";
        foreach (var renderer in renderers)
        {
            if (renderer.transform.parent == null || renderer.transform.parent.name != "V3BaseBody")
                continue;

            humanoid = true;
            switch (renderer.name)
            {
                case "V3Head":
                    head = renderer;
                    break;
                case "V3Eye_L":
                    leftEye = Visibility(renderer);
                    break;
                case "V3Eye_R":
                    rightEye = Visibility(renderer);
                    break;
            }
        }

        if (!humanoid)
            return;

        string state = $"eyes={leftEye}/{rightEye}";
        if (head == null)
            state = "head renderer missing; " + state;
        else
        {
            var mesh = head.sharedMesh;
            var material = head.sharedMaterial;
            var root = head.rootBone;
            state = $"head={Visibility(head)}; selfActive={head.gameObject.activeSelf}; " +
                $"mesh={(mesh == null ? "none" : $"{mesh.name} ({mesh.vertexCount} vertices, id {mesh.GetInstanceID()})")}; " +
                $"material={(material == null ? "none" : material.name)}; " +
                $"root={(root == null ? "none" : root.name)}; bones={head.bones.Length}; " +
                $"bounds={head.localBounds}; {state}";
        }

        if (lastState.TryGetValue(body, out string previous) && previous == state)
            return;

        lastState[body] = state;
        log($"Head trace frame {Time.frameCount}, body {body.GetInstanceID()}, {stage}: {state}");
    }

    internal void Prune()
    {
        foreach (var body in new List<BodyViewAsset>(lastState.Keys))
        {
            if (!body)
                lastState.Remove(body!);
        }
    }

    private static string Visibility(SkinnedMeshRenderer renderer) =>
        $"[active={renderer.gameObject.activeInHierarchy}, enabled={renderer.enabled}, " +
        $"forceOff={renderer.forceRenderingOff}, visible={renderer.isVisible}]";
}
