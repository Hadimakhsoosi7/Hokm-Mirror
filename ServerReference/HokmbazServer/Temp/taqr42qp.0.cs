#line 1 "LivekitWebhook"
using System;
using System.Linq;
using System.Collections.Generic;
using TetraEngine.Runtime;
using TetraEngine.Data;
using Newtonsoft.Json.Linq; 
public class LivekitWebhook : LiveScript 
{
        string apiKey    = "APIEVS6iBUa797w";
    string apiSecret = "frJglx8dgKLyUrUW6pR8LTpoG7fVaeEOdisYCe5dBmAA";
    public override void OnStartup()
    {
        Debug.Log("LivekitWebhook is started");
        EventManager.OnWebhookPipeline += OnWebhookPipeline;
    }
    public override void OnDestroy()
    {
        Debug.Log("LivekitWebhook is OnDestroy");
        EventManager.OnWebhookPipeline -= OnWebhookPipeline;
    }
    void OnWebhookPipeline(ActionPipeline<WebHookRequest> pipeline)
    {
        if( pipeline.item.name == "sda123dsfsdkfsdjifjsdfnsbdf-generate-token")
       {
           pipeline.Accept();  
           var token                   = Livekit.GenerateToken(apiSecret,apiKey,pipeline.item.GetQueryParam("room"),pipeline.item.GetQueryParam("user"),TimeSpan.FromHours(1));
           pipeline.item.response.data = token ; 

           pipeline.Pass();  
           
       }
     
    }

}