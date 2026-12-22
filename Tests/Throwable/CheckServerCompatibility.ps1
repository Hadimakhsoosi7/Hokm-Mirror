$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '../..')
$server = Get-Content (Join-Path $root 'ServerUpdates/Entities/Manager/ThrowableManager/ThrowableManager.cs') -Raw

# Keep these API stand-ins valid in C# 5 too, so newer client syntax cannot mask server incompatibility.
$hostCode = @'
using System;
using System.Collections.Generic;
namespace ThrowableServerCompatibility
{
    public class RPCAttribute : Attribute { }
    public class RPCResponse { public void Echo(object value) { } }
    public class FlexData
    {
        private readonly Dictionary<string, FlexData> fields = new Dictionary<string, FlexData>();
        public FlexData this[string name]
        {
            get
            {
                if (!fields.ContainsKey(name)) fields[name] = new FlexData();
                return fields[name];
            }
        }
        public int asInt;
        public string asString;
        public int asIntDef(int fallback) { return asInt; }
        public string asStringDef(string fallback) { return asString ?? fallback; }
    }
    public class User
    {
        public string Id = "test";
        public FlexData ClientFlexData = new FlexData(), ServerFlexData = new FlexData();
        public Entity GetEntity(string name, string group) { return null; }
        public void Analytics(string name, int amount, string type) { }
    }
    public class Entity { public object Invoke(string method, object[] arguments) { return null; } }
    public static class UserManager { public static void Get(string id, Action<User> callback) { callback(null); } }
'@
$code = $hostCode + "`n" + $server + "`n}"
$references = (Get-ChildItem (Join-Path $PSHOME 'ref/*.dll')).FullName + [Newtonsoft.Json.Linq.JObject].Assembly.Location
Add-Type -TypeDefinition $code -ReferencedAssemblies $references -CompilerOptions '/langversion:5', '/nowarn:1701'
Write-Host 'Complete ThrowableManager compiled successfully with C# 5 and Tetra API stand-ins.'
