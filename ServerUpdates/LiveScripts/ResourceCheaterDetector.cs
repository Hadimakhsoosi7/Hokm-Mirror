using System;
using System.Linq;
using System.Collections.Generic;
using TetraEngine.Runtime;
using TetraEngine.Data;
using Newtonsoft.Json.Linq; 
public class ResourceCheaterDetector : LiveScript 
{
    public override void OnStartup()
    {
        Debug.Log("ResourceCheaterDetector is started");
        EventManager.OnChangeResource += OnChangeResource;
        EventManager.OnOnlineUser += OnLogin;
        EventManager.OnOfflineUser += OnOfflineUser;
    }
    public override void OnDestroy()
    {
        Debug.Log("ResourceCheaterDetector is OnDestroy");
        EventManager.OnChangeResource -= OnChangeResource;
        EventManager.OnOnlineUser -= OnLogin;
        EventManager.OnOfflineUser -= OnOfflineUser;
    }
    void OnLogin(User user)
    {
        var sum = user.GetPurchases().Sum(i=> i.PriceIRR);
        
        if( sum < 610000 && (Time.UtcTime - user.InstallDateTime ).TotalDays < 50 )
        {
            if( user.ServerFlexData["resource"]["Gem"]["source"].asInt > 6000 )
                Analytics.AddRecord("ResourceAlert" , "userId" , user.Id , 
            "gems" ,user.ServerFlexData["resource"]["Gem"]["source"].asInt , 
            "coins", user.ServerFlexData["resource"]["Coin"]["source"].asInt);
            
            
            if( user.ServerFlexData["resource"]["Coin"]["source"].asInt > 250000 )
                Analytics.AddRecord("ResourceAlert" , "userId" , user.Id , 
            "gems" ,user.ServerFlexData["resource"]["Gem"]["source"].asInt , 
            "coins", user.ServerFlexData["resource"]["Coin"]["source"].asInt);
        }
    }
    void OnOfflineUser(User user)
    {
    }
    void OnChangeResource(User user , string resourceName , float fromValue , float toValue, string reason)
    {
        float delta = toValue - fromValue;
        
        if( reason == "Spin" && delta > 0)
        {
            Debug.Log("Spin cheater " + user.Id);
        }
        
        if( user.GetPurchases().Count() < 2 )
        {
            if( delta > 0)
            {
               if( RateLimit.Inc(user.Id + "_" + resourceName + "_source" , 1 , 20 , TimeSpan.FromSeconds(60)))
                   Debug.Log("RateLimit count source: " + user.Id + " " + resourceName );
            }
            if( delta <= 0)
            {
                if( RateLimit.Inc(user.Id + "_" + resourceName + "_sink" , 1 , 20 , TimeSpan.FromSeconds(60)))
                    Debug.Log("RateLimit count sink: " + user.Id + " " + resourceName );
            }  
        }      
        //Debug.Log("OnChangeResource " + user.Id + "  " + resourceName + " " + delta + " " + reason );
    
        if( (resourceName == "Coin" && delta > 500000 ) || (resourceName == "Gem" && delta > 21000))
        {
            FlexData f = new FlexData();
            f["name"].asString = resourceName;
            f["type"].asString = "inc";
            f["type"].asInt = (int)delta;
            f["desc"].asString = reason;
            user.ActivityLog("ResourceCheat" ,f);
            Analytics.AddRecord("ResourceCheat" , "userId" , user.Id , "resourceName" , resourceName , "amount", (int)delta);
        }
        
        NegetiveResourceCheatDetector(user);
        //Log.Add("../log/OnChangeResource.txt" , user.Id+"\t" + resourceName + "\t" + delta + "\t" + reason);
    }   

    void NegetiveResourceCheatDetector( User user )
    {
        bool gemCheater  = user.GetResource("Gem",0) < 0;
        bool coinCheater = user.GetResource("Coin",0) < 0;        
        
        if( gemCheater || coinCheater)
        {
            Debug.Log("NegetiveResource Cheater " + user.Id);
            user.BanFromDeviceId();
              FlexData f = new FlexData();
              f["time"].asString = "Infinity";
            f["reason"].asString = "Cheat";
            user.ActivityLog("AutoBan" ,f);
        }
            
    }

}