using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.ExceptionServices;
using TetraEngine.Runtime;
using TetraEngine.Data;

public class RpcExceptionLogger : LiveScript
{
    [ThreadStatic] private static bool isLogging;
    private readonly Dictionary<string, int> counts = new Dictionary<string, int>();

    public override void OnStartup()
    {
        AppDomain.CurrentDomain.FirstChanceException += OnFirstChance;
        Debug.Log("RpcExceptionLogger is started");
    }

    public override void OnDestroy()
    {
        AppDomain.CurrentDomain.FirstChanceException -= OnFirstChance;
    }

    private void OnFirstChance(object sender, FirstChanceExceptionEventArgs e)
    {
        var wrapper = e.Exception as TargetInvocationException;
        if (wrapper == null || wrapper.InnerException == null || isLogging) return;

        isLogging = true;
        try
        {
            Exception inner = wrapper.InnerException;
            string stack = inner.StackTrace ?? "";
            string key = inner.GetType().Name + "|" + inner.Message + "|" + stack.Split('\n')[0];

            int count;
            lock (counts)
            {
                if (counts.Count > 500) counts.Clear();
                counts.TryGetValue(key, out count);
                count++;
                counts[key] = count;
            }

            // Log the first hit, then once per 100 hits, to survive bursts.
            if (count == 1 || count % 100 == 0)
            {
                if (stack.Length > 1500) stack = stack.Substring(0, 1500);
                Debug.Log("[RpcError] count=" + count + " " + inner.GetType().Name + ": " + inner.Message + "\n" + stack);
            }
        }
        catch { }
        finally
        {
            isLogging = false;
        }
    }
}