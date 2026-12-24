using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

// Lets a script on this PC ask this open editor to run one static editor method at a time.
// BuildBridge/request.txt holds "Namespace.Class.Method" and then one argument per line; the log and verdict go to BuildBridge/result.txt.
[InitializeOnLoad]
public static class Bridge
{
    const string Dir = "BuildBridge", Request = Dir + "/request.txt", Result = Dir + "/result.txt";
    public static string[] Args = Environment.GetCommandLineArgs();
    static double next;

    static Bridge()
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(Dir + "/loaded.txt", DateTime.UtcNow.ToString("o"));
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (EditorApplication.timeSinceStartup < next) return;
        next = EditorApplication.timeSinceStartup + .5;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists(Request)) return;
        var lines = File.ReadAllLines(Request).Where(l => l.Length > 0).ToArray();
        File.Delete(Request);
        var log = new StringBuilder(); var verdict = "OK";
        Application.LogCallback grab = (m, s, t) => { log.Append(t).Append(": ").AppendLine(m); if (t == LogType.Exception) log.AppendLine(s); };
        Application.logMessageReceived += grab;
        try
        {
            if (lines[0] == "refresh") AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            else
            {
                Args = lines; int dot = lines[0].LastIndexOf('.');
                var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(lines[0].Substring(0, dot))).FirstOrDefault(t => t != null);
                var method = type?.GetMethod(lines[0].Substring(dot + 1), BindingFlags.Static | BindingFlags.Public);
                if (method == null) throw new Exception("no method " + lines[0]);
                method.Invoke(null, null);
            }
        }
        catch (Exception e) { verdict = "FAILED"; log.AppendLine((e is TargetInvocationException && e.InnerException != null ? e.InnerException : e).ToString()); }
        finally { Application.logMessageReceived -= grab; }
        File.WriteAllText(Result + ".tmp", verdict + "\n" + log); File.Delete(Result); File.Move(Result + ".tmp", Result);
    }
}
