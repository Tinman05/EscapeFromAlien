using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using NavMeshBuilder = UnityEngine.AI.NavMeshBuilder;

/// Rebuilds the alien walking areas from the open scene. Changes only the two NavMesh assets, never the scene.
[InitializeOnLoad]
public static class AlienPathBaker
{
    static AlienPathBaker()
    {
        EditorApplication.playModeStateChanged += change =>
        {
            if (change == PlayModeStateChange.ExitingEditMode) Bake();
        };
        EditorSceneManager.sceneSaved += scene => Bake();
    }

    [MenuItem("Tools/Rebuild Alien Paths")]
    public static void Bake()
    {
        var paths = Object.FindFirstObjectByType<AlienPaths>();
        if (!paths || !paths.lab || !paths.vent) return;
        Physics.SyncTransforms();

        var sources = Colliders(paths.labBounds);
        float floor = paths.transform.position.y;
        foreach (var root in paths.decor)
            foreach (var part in root.GetComponentsInChildren<MeshRenderer>())
            {
                var filter = part.GetComponent<MeshFilter>();
                if (!filter || !filter.sharedMesh || !part.enabled) continue;
                // Flat on the floor, or high enough to walk under.
                if (part.bounds.max.y < floor + 0.15f || part.bounds.min.y > floor + 1.3f) continue;
                if (paths.gates.Contains(part.transform))
                {
                    AddGate(part, floor, sources);
                    continue;
                }
                var box = filter.sharedMesh.bounds;
                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Box,
                    transform = part.transform.localToWorldMatrix * Matrix4x4.Translate(box.center),
                    size = box.size,
                    area = 1 // not walkable
                });
            }
        // The vent has its own area.
        sources.Add(new NavMeshBuildSource
        {
            shape = NavMeshBuildSourceShape.ModifierBox,
            transform = Matrix4x4.Translate(paths.ventBounds.center),
            size = paths.ventBounds.size,
            area = 1
        });
        Build(paths.lab, sources, paths.labBounds, paths.labRadius, 1.7f);
        Build(paths.vent, Colliders(paths.ventBounds), paths.ventBounds, paths.ventRadius, 0.9f);
    }

    /// Aliens stay off a gate: from the floor in front they reach a player anywhere on it.
    static void AddGate(MeshRenderer gate, float floor, List<NavMeshBuildSource> sources)
    {
        foreach (var machine in AlienPaths.GateMachines(gate.GetComponent<MeshFilter>()))
            sources.Add(new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box,
                transform = gate.transform.localToWorldMatrix * Matrix4x4.Translate(machine.center),
                size = machine.size,
                area = 1
            });
        Bounds whole = gate.bounds;
        sources.Add(new NavMeshBuildSource
        {
            shape = NavMeshBuildSourceShape.ModifierBox,
            transform = Matrix4x4.Translate(new Vector3(whole.center.x, floor, whole.center.z)),
            size = new Vector3(whole.size.x, 0.6f, whole.size.z),
            area = 1
        });
    }

    static List<NavMeshBuildSource> Colliders(Bounds bounds)
    {
        var sources = new List<NavMeshBuildSource>();
        NavMeshBuilder.CollectSources(bounds, 1, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
        // Closed doors and grates count as walls; loose things that move do not.
        return sources.Where(s => !s.component || !s.component.GetComponentInParent<Rigidbody>() || s.component.GetComponentInParent<VentGrate>()).ToList();
    }

    static void Build(NavMeshData data, List<NavMeshBuildSource> sources, Bounds bounds, float radius, float height)
    {
        var settings = NavMesh.GetSettingsByID(0);
        settings.agentRadius = radius;
        settings.agentHeight = height;
        settings.agentClimb = 0.25f;
        settings.agentSlope = 30f;
        settings.overrideVoxelSize = true;
        settings.voxelSize = 0.1f;
        settings.minRegionArea = 2f;
        NavMeshBuilder.UpdateNavMeshData(data, settings, sources, bounds);
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssetIfDirty(data);
    }
}
