using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class DuplicateCleaner
{
    const string M = "Tools/Duplicates/";

    static string F(float v) { return (Mathf.Round(v * 1000f) / 1000f).ToString("0.###", CultureInfo.InvariantCulture); }
    static bool IsContent(GameObject go) { return go.GetComponent<Renderer>() != null || go.GetComponent<Light>() != null; }

    static string Key(GameObject go)
    {
        var t = go.transform;
        var sb = new StringBuilder(go.name).Append('|');
        Vector3 p = t.position, s = t.lossyScale; Quaternion q = t.rotation;
        foreach (var v in new[] { p.x, p.y, p.z, q.x, q.y, q.z, q.w, s.x, s.y, s.z }) sb.Append(F(v)).Append(',');
        var mf = go.GetComponent<MeshFilter>();
        sb.Append(mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : "-").Append('|');
        var r = go.GetComponent<Renderer>();
        if (r != null) foreach (var m in r.sharedMaterials) sb.Append(m != null ? m.name : "null").Append(',');
        var l = go.GetComponent<Light>();
        if (l != null) sb.Append("light").Append(l.type);
        return sb.ToString();
    }

    static void Collect(Transform t, List<GameObject> list)
    {
        list.Add(t.gameObject);
        for (int i = 0; i < t.childCount; i++) Collect(t.GetChild(i), list);
    }

    static List<GameObject> AllObjects()
    {
        var list = new List<GameObject>();
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Collect(root.transform, list);
        return list;
    }

    static HashSet<GameObject> FindDuplicates()
    {
        var seen = new HashSet<string>();
        var dups = new HashSet<GameObject>();
        foreach (var go in AllObjects())
        {
            if (!IsContent(go)) continue;
            if (!seen.Add(Key(go))) dups.Add(go);
        }
        return dups;
    }

    static string PathOf(GameObject go)
    {
        var n = go.name; var t = go.transform.parent;
        while (t != null) { n = t.name + "/" + n; t = t.parent; }
        return n;
    }

    static bool AllContentFlagged(GameObject root, HashSet<GameObject> dups)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (IsContent(t.gameObject) && !dups.Contains(t.gameObject)) return false;
        return true;
    }

    [MenuItem(M + "1 Report")]
    static void Report()
    {
        var dups = FindDuplicates();
        Debug.Log("Duplicate objects: " + dups.Count + " of " + AllObjects().Count + " total");
        int shown = 0;
        foreach (var go in dups) { if (shown++ >= 40) break; Debug.Log(PathOf(go), go); }
    }

    [MenuItem(M + "2 Select duplicates")]
    static void SelectDups()
    {
        Selection.objects = new List<GameObject>(FindDuplicates()).ToArray();
    }

    [MenuItem(M + "3 Delete duplicates")]
    static void DeleteDups()
    {
        var dups = FindDuplicates();
        var toDelete = new List<GameObject>();
        int skipped = 0;
        foreach (var go in dups)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(go))
            {
                var root = PrefabUtility.GetOutermostPrefabInstanceRoot(go);
                if (root != null && AllContentFlagged(root, dups)) { if (!toDelete.Contains(root)) toDelete.Add(root); }
                else skipped++;
            }
            else toDelete.Add(go);
        }
        foreach (var go in toDelete) if (go != null) Undo.DestroyObjectImmediate(go);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("Deleted " + toDelete.Count + " objects. Skipped (partly unique prefab parts): " + skipped);
    }

    static bool HasSameNameSibling(GameObject go)
    {
        var parent = go.transform.parent;
        if (parent == null)
        {
            foreach (var r in SceneManager.GetActiveScene().GetRootGameObjects()) if (r != go && r.name == go.name) return true;
            return false;
        }
        for (int i = 0; i < parent.childCount; i++)
        {
            var c = parent.GetChild(i).gameObject;
            if (c != go && c.name == go.name) return true;
        }
        return false;
    }

    [MenuItem(M + "4 Delete empty copies")]
    static void DeleteEmptyCopies()
    {
        int n = 0; bool again = true;
        while (again)
        {
            again = false;
            foreach (var go in AllObjects())
            {
                if (go.transform.childCount != 0 || go.GetComponents<Component>().Length != 1) continue;
                if (PrefabUtility.IsPartOfPrefabInstance(go) || !HasSameNameSibling(go)) continue;
                Undo.DestroyObjectImmediate(go); n++; again = true; break;
            }
        }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("Deleted " + n + " empty copies.");
    }
}