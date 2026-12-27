param([string]$Revision)
$ErrorActionPreference='Stop'
function ReadShopScript([string]$Name) {
    $path="Assets/_Scripts/Shop/$Name.cs"
    if (!$Revision) { return Get-Content -Raw "$PSScriptRoot/../../$path" }
    $lines=git -C "$PSScriptRoot/../.." show "${Revision}:$path"
    if ($LASTEXITCODE) { throw "Cannot read $path" }
    return $lines -join "`n"
}
$shop=ReadShopScript ShopManager
$slot=ReadShopScript ProductSlotUI
$expected=switch -Regex ($shop) {
    'AddComponent<WebStoreBridge>' { 'web'; break }
    'AddComponent<BazaarStoreBridge>' { 'bazaar'; break }
    'AddComponent<MyketStoreBridge>' { 'myket'; break }
    default { 'unknown' }
}
$start=$shop.IndexOf('private const string DefaultStore')
$end=$shop.IndexOf('};',$start)+2
$storeCode=$shop.Substring($start,$end-$start)
$viewport=($slot -split "`n" | Where-Object { $_ -match 'var viewport =' })
if (!$viewport) { throw 'Viewport selection missing' }
$code=@"
public static class ShopChecks {
    public interface IStoreBridge {}
    class WebStoreBridge : IStoreBridge {}
    class MyketStoreBridge : IStoreBridge {}
    class BazaarStoreBridge : IStoreBridge {}
    static IStoreBridge _cachedBridge;
    $storeCode
    class RectTransform {
        public static implicit operator bool(RectTransform value) => value != null;
    }
    class Scroll {public RectTransform viewport;public object transform;}
    static RectTransform SelectViewport(Scroll analyticsScroll) {
        $viewport
        return viewport;
    }
    public static void Run() {
        if (ActiveStore != "$expected") throw new System.Exception("Wrong default store");
        foreach (var bridge in new IStoreBridge[]{new BazaarStoreBridge(),new WebStoreBridge(),new MyketStoreBridge()}) {
            _cachedBridge=bridge;
            if (ActiveStore != bridge.GetType().Name.Replace("StoreBridge","").ToLowerInvariant())
                throw new System.Exception("Active bridge must take precedence");
        }
        var scroll=new Scroll{transform=new RectTransform()};
        if(SelectViewport(scroll)!=scroll.transform) throw new System.Exception("Missing fallback");
        scroll.viewport=new RectTransform();
        if(SelectViewport(scroll)!=scroll.viewport) throw new System.Exception("Explicit viewport ignored");
    }
}
"@
Add-Type -TypeDefinition $code
[ShopChecks]::Run()
"OK viewport and store ($expected) $Revision"
