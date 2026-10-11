using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class LightProbeSetup
{
    const string ReportPath =
        @"C:\Users\vimuk\AppData\Local\Temp\claude\D--Unity-overgrowth\ad71afcc-2d9d-4b90-bdbe-3df40d64038d\scratchpad\probe_report.txt";
    const float H = 1.2f;

    [MenuItem("Tools/Light Probes - Create")]
    public static void Create()
    {
        var pts = new List<Vector3>();
        void P(float x, float floorY, float z) => pts.Add(new Vector3(x, floorY + H, z));

        // Airlock + short route (floor 0)
        P(23.5f, 0, 3); P(26.5f, 0, 3);
        P(29, 0, 3); P(32.5f, 0, 3);
        foreach (float z in new[] { 7f, 11f, 15f, 19f }) P(32.5f, 0, z);

        // West route (floor 0)
        foreach (float x in new[] { 7.5f, 11.5f, 15.5f, 19.5f }) P(x, 0, 3);
        foreach (float z in new[] { 7f, 11f, 15f, 19f, 23f, 27f }) P(7.5f, 0, z);
        P(11, 0, 28.5f); P(14, 0, 28.5f);

        // Atrium 5 m grid (floor 0), offset to keep clear of the crates
        foreach (float x in new[] { 17.5f, 22.5f, 27.5f, 32.5f })
            foreach (float z in new[] { 22.5f, 27.5f, 32.5f, 37.5f })
                if (!(x == 32.5f && z >= 22 && z <= 31)) P(x, 0, z); // keep off the catwalk ramp lane

        // Catwalk (floor 4.5): north walk, east walk, ramp (sloped)
        foreach (float x in new[] { 17f, 21f, 25f, 29f, 33f }) P(x, 4.5f, 39);
        P(34, 4.5f, 35); P(34, 4.5f, 32);
        foreach (float z in new[] { 23.5f, 27f, 30f })
            P(34, 2.15f + (z - 26.5f) * 0.486f, z);

        // Labs: hall row (floor 4.5) and side-room probes
        foreach (float x in new[] { 13f, 18f, 23f, 28f, 33f }) P(x, 4.5f, 42);
        foreach (float x in new[] { 14f, 20f, 26f, 32f }) { P(x, 4.5f, 46); P(x, 4.5f, 50); }

        // Ramp down from labs to lower level (sloped)
        foreach (float x in new[] { 38f, 42f, 46f })
            P(x, 4.5f - (x - 35f) * (5.5f / 12f), 42.5f);

        // Lower level (floor -1)
        foreach (float x in new[] { 49f, 53f, 57f, 59.5f }) P(x, -1, 42.5f);
        foreach (float z in new[] { 38f, 34f, 30f }) P(59.5f, -1, z);
        foreach (float x in new[] { 51f, 55f }) P(x, -1, 26.5f);
        P(59.5f, -1, 26.5f);
        foreach (float z in new[] { 16f, 20f, 24f }) P(50.5f, -1, z);

        // Kennel
        foreach (float x in new[] { 51.5f, 55.5f })
            foreach (float z in new[] { 30f, 34f, 38f }) P(x, -1, z);

        // Reactor room (kept clear of the core at x52-55, z6.5-9.5)
        foreach (float x in new[] { 48.5f, 53.5f, 58.5f }) { P(x, -1, 12); P(x, -1, 5.5f); }
        P(48.5f, -1, 8); P(58.5f, -1, 8);

        // Hierarchy: Lighting/LightProbes at the origin so local == world
        var lighting = GameObject.Find("Lighting");
        if (lighting == null) { System.IO.File.WriteAllText(ReportPath, "No 'Lighting' parent found."); return; }
        var t = lighting.transform.Find("LightProbes");
        GameObject go;
        if (t == null)
        {
            go = new GameObject("LightProbes");
            go.transform.SetParent(lighting.transform, false);
            go.transform.position = Vector3.zero;
        }
        else go = t.gameObject;

        var grp = go.GetComponent<LightProbeGroup>();
        if (grp == null) grp = go.AddComponent<LightProbeGroup>();
        grp.probePositions = pts.ToArray();
        EditorUtility.SetDirty(grp);
        EditorSceneManager.MarkAllScenesDirty();

        System.IO.File.WriteAllText(ReportPath,
            $"LightProbes at {go.transform.position}, parent={go.transform.parent.name}, probes={pts.Count}\n");
    }
}
