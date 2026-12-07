using System;
using System.Linq;
using System.Collections.Generic;
using TetraEngine.Runtime;
using TetraEngine.Data;
using Newtonsoft.Json.Linq;
using System.Text.RegularExpressions;
public class AccountRecoveryHandler : LiveScript
{
public override void OnStartup()
{
Debug.Log("AccountRecoveryHandler is started");
EventManager.OnWebhookPipeline += OnWebhookPipeline;
}
public override void OnDestroy()
{
Debug.Log("AccountRecoveryHandler is OnDestroy");
EventManager.OnWebhookPipeline -= OnWebhookPipeline;
}
void OnWebhookPipeline(ActionPipeline<WebHookRequest> pipeline)  
{  
    // if( pipeline.accept)  
    //   return;
   
    // Debug.Log(">>> WEBHOOK HIT! Name: " + pipeline.item.name +   
    //           " | Method: " + pipeline.item.method +   
    //           " | From: " + pipeline.item.GetQueryParam("from") +   
    //            " | Message: " + pipeline.item.GetQueryParam("message"));

   // ** تغییر ۱: اضافه کردن try-catch برای جلوگیری از کرش موتور تترا **  
   try   
   {  
       //https://sv1.hokmbaz.ir/v1/hokmlan/web-hook/kaveh-negar-hjfnms76363jfsdfpoweurewrhgfdkwer  
        if( pipeline.item.name == "kaveh-negar-hjfnms76363jfsdfpoweurewrhgfdkwer" && (pipeline.item.method.ToLower() == "get" || pipeline.item.method.ToLower() == "post"))  
       {  
           pipeline.Accept();
           
           var fromPhoneNumber = pipeline.item.GetQueryParam("from");  
           var message         = pipeline.item.GetQueryParam("message");      
           var messageid       = pipeline.item.GetQueryParam("messageid");         
           var code            = FindCodeInMessage(message);  
           if( code != null)  
               OnReceiveSMSCode(code,fromPhoneNumber);  
           pipeline.item.response.status = WebhookResponseStatus.Ok;  
           pipeline.item.response.data   = "OK";   
           pipeline.Pass();  
           //Debug.Log(pipeline.item.name );  
       }  
       else  
           if( pipeline.item.name == "generate-recovery-sms-text" && (pipeline.item.method == "post" || pipeline.item.method == "POST")) // ** تغییر ۲: چک کردن امن POST **  
       {  
           pipeline.Accept();
           
           var authorization = pipeline.item.GetHeader("Authorization");

           var clientToken = GenerateAuthToken(20);  
           var code        = GenerateCode();  
           //var smsText     = "برای ادامه روی ارسال پیام کلیک کن و سریع برگرد به بازی و منتظر شمارنده باش تا اکانتت متصل بشه\nکد اتصال [C]".Replace("[C]",code);  
           var smsText = "برای ادامه روی ارسال پیام کلیک کن و سریع برگرد به بازی و منتظر شمارنده باش تا اکانتت متصل بشه. کد: " + code;
           
           if( authorization == null)  
           {  
               // Debug.Log("Tut Recovery request");  
               var flexData = new FlexData();  
               flexData["type"].asString = "withoutLoginToken";  
               flexData["clientToken"].asString = clientToken;  
               flexData["code"].asString = code;  
               flexData["verify"].asBool = false;
               
               Cache.SetFlexData("recovery_account_clientToken_" + clientToken ,flexData, 1000 * 60 * 10 );  
               Cache.SetFlexData("recovery_account_code_" + code ,flexData, 1000 * 60 * 10 );  
               
               //Response.....  
               var jsonResult = new JObject();  
               jsonResult["sms_text"] = smsText;  
               jsonResult["client_token"] = clientToken;   
               jsonResult["destination"] = "10000001847";   
               
               pipeline.item.response.status = WebhookResponseStatus.Ok;  
               pipeline.item.response.data   = jsonResult.ToString();   
               pipeline.Pass();  
               //Debug.Log("Recovery start");  
           }  
           else  
           {  
               UserManager.GetWithLoginToken(authorization , (user)=>  
               {  
                   if( user != null)  
                   {  
                       var flexData = new FlexData();  
                       flexData["type"].asString = "withLoginToken";  
                       flexData["clientToken"].asString = clientToken;  
                       flexData["code"].asString = code;  
                       flexData["accountId"].asString = user.Id;   
                       flexData["verify"].asBool = false;
                       
                       Cache.SetFlexData("recovery_account_clientToken_" + clientToken ,flexData, 1000 * 60 * 10 );  
                       Cache.SetFlexData("recovery_account_code_" + code ,flexData, 1000 * 60 * 10 );  
                       
                       //Response.....  
                       var jsonResult = new JObject();  
                       jsonResult["sms_text"] = smsText;  
                       jsonResult["client_token"] = clientToken;   
                       jsonResult["destination"] = "10000001847";                        
                       pipeline.item.response.status = WebhookResponseStatus.Ok;  
                       pipeline.item.response.data   = jsonResult.ToString();   
                       pipeline.Pass();  
                       //Debug.Log("Generate recovery code :" + code + " " + user.UniqueId) ;  
                       //..............  
                   }  
                   else  
                   {  
                       pipeline.item.response.status = WebhookResponseStatus.NotFound;  
                       pipeline.Pass();                 
                   }  
               }  
               );  
            }  
       }     
       else  
           if( pipeline.item.name == "recovery-get-access-token" && (pipeline.item.method == "post" || pipeline.item.method == "POST")) // ** تغییر ۲ **  
       {  
           pipeline.Accept();  
           var client_token = pipeline.item.GetQueryParam("client_token");
               
           var rKey = "recovery_account_clientToken_" + client_token;  
           if( Cache.IsExist(rKey))  
           {

               var flexData   = Cache.GetAsFlexData(rKey);  
               
               //Response.....  
               var jsonResult = new JObject();  
               if( flexData["verify"].asBool)  
               {  
                   jsonResult["state"] = "verify" ;  
                   jsonResult["sms_code"] = flexData["code"].asString ;                
                   jsonResult["phoneNumber"] = flexData["phoneNumber"].asString ;  
                   jsonResult["access_token"] = flexData["access_token"].asString ;                  
               }  
               else  
                   jsonResult["state"] = "waiting-for-sms" ;                

               pipeline.item.response.status = WebhookResponseStatus.Ok;        
               pipeline.item.response.data   = jsonResult.ToString();        
           }  
           else  
           {  
                pipeline.item.response.status = WebhookResponseStatus.NotFound;                    
           }
           
           pipeline.Pass();  
       }  
       else  
           if( pipeline.item.name == "recovery-list-accounts" && (pipeline.item.method == "post" || pipeline.item.method == "POST")) // ** تغییر ۲ **  
       {  
           pipeline.Accept();  
           var access_token = pipeline.item.GetQueryParam("access_token");
               
           var rKey = "recovery_account_accessToken_" + access_token;  
           if( Cache.IsExist(rKey))  
           {

               var flexData   = Cache.GetAsFlexData(rKey);  
               
               var phoneNumber = (string)flexData["phoneNumber"].asString;
               
               UserManager.GetUsersWithPhoneNumber(phoneNumber,(accountsRes)=>  
               {  
                   var result   = new JObject();  
                   var accounts = new JArray();  
                   result["accounts"] = accounts;
                   
                   foreach(var acc in accountsRes)  
                   {  
                       var accObj = new JObject();  
                       accObj["id"] = acc.Id;  
                       accObj["uniqueId"] = acc.UniqueId;  
                       accObj["loginToken"] = acc.LoginToken;                        
                       accObj["nickName"] = acc.Nickname;   
                       accObj["trophy"] = (int)acc.GetResource("Trophy");  
                       accObj["level"] = (int)acc.GetResource("Level");  
                       accObj["installDateTime"] = acc.InstallDateTime;                        
                       accounts.Add(accObj);  
                   }  
                   if( accountsRes.Count > 0 )  
                       accountsRes.FirstOrDefault().Analytics("PhoneNumber:Recovery",1);  
                   pipeline.item.response.status = WebhookResponseStatus.Ok;        
                   pipeline.item.response.data   = result.ToString();  
                   pipeline.Pass();     
               }  
               );
               
   
           }  
           else  
           {  
                pipeline.item.response.status = WebhookResponseStatus.NotFound;      
                pipeline.Pass();  
           }
           
           
       }        
       else  
           if( pipeline.item.name == "recovery-bind-account" && (pipeline.item.method == "post" || pipeline.item.method == "POST")) // ** تغییر ۲ **  
       {  
           pipeline.Accept();  
           var access_token = pipeline.item.GetQueryParam("access_token");
               
           var rKey = "recovery_account_accessToken_" + access_token;  
           if( Cache.IsExist(rKey))  
           {

               var flexData  = Cache.GetAsFlexData(rKey);  
               var accountId = flexData["accountId"].asString;  
               var phoneNumber =  flexData["phoneNumber"].asString;  
               if( accountId != null && accountId!= "")  
               {  
                   UserManager.Get(accountId,(user)=>  
                   {  
                       if( user != null)  
                       {  
                           //Debug.Log("Bind phone number to this account " + user.Id);  
                            user.Analytics("PhoneNumber:Bind",1);  
                            user.SetPhoneNumber(phoneNumber);

                            user.UpdateEntity("Global","GameSetup");  
                            var jsonResult                = new JObject();  
                            jsonResult["bindPhoneNumber"] = phoneNumber;
                            
                            pipeline.item.response.status = WebhookResponseStatus.Ok;        
                            
                           
                            pipeline.item.response.data   = jsonResult.ToString();      
                            pipeline.Pass();   
                      }  
                      else  
                      {  
                           pipeline.item.response.status = WebhookResponseStatus.NotFound;  
                           pipeline.Pass();   
                      }  
                   }  
                   );
                     
               }  
               else  
               {  
                   pipeline.item.response.status = WebhookResponseStatus.NotFound;  
                   pipeline.Pass();  
               }
  
           }  
           else  
           {  
                pipeline.item.response.status = WebhookResponseStatus.NotFound;   
                pipeline.Pass();                
           }
           
   
       }   
       else  
       {  
           // ** تغییر ۳: اگر درخواست به هیچکدام از شرط‌ها نخورد، کانکشن را ببند تا ۵۰۲ ندهد و لاگ بگیر **  
           // Debug.Log("Unknown Webhook Received! Name: " + pipeline.item.name + " Method: " + pipeline.item.method);  
           //  pipeline.item.response.status = WebhookResponseStatus.NotFound;  
           /// pipeline.Pass();  
       }  
   }  
   catch (Exception ex)  
   {  
       // ** تغییر ۴: گرفتن خطای مرگبار سرور تا بتوانیم مشکل را دیباگ کنیم **  
       Debug.Log("--- WEBHOOK FATAL CRASH --- : " + ex.Message);  
       pipeline.item.response.status = WebhookResponseStatus.NotFound;  
       pipeline.item.response.data = "Crash";  
       pipeline.Pass();  
   }  
}

void OnReceiveSMSCode( string code , string fromPhoneNumber)  
{  
   var rKey = "recovery_account_code_" + code;
   
   if( Cache.IsExist(rKey))  
   {  
       var accessToken = GenerateAuthToken(40);
                  
       var flexData = Cache.GetAsFlexData(rKey);  
       
       flexData["verify"].asBool = true;  
       flexData["phoneNumber"].asString = fromPhoneNumber;  
       flexData["access_token"].asString = accessToken;
       
       var rKey2 = "recovery_account_clientToken_" + flexData["clientToken"].asString ;  
       var rKey3 = "recovery_account_accessToken_" + accessToken ;
       
       Cache.SetFlexData(rKey  , flexData, 1000 * 60 * 10 );  
       Cache.SetFlexData(rKey2 , flexData, 1000 * 60 * 10 );  
       Cache.SetFlexData(rKey3 , flexData, 1000 * 60 * 10 ); 
       

        UserManager.GetUsersWithPhoneNumber(fromPhoneNumber,(accountsRes)=>  
        {  
            if( accountsRes.Count == 0 )  
            {  
                //Auto bind...  
                var accountId = flexData["accountId"].asString;  
                if( accountId != null && accountId!= "")  
                {  
                    UserManager.Get(accountId,(user)=>  
                    {  
                        if( user != null && !user.IsVerifyPhoneNumber)  
                        {  
                            Debug.Log("Auto binding. " + fromPhoneNumber + " :" + user.Id);

                            //Debug.Log("Bind phone number to this account " + user.Id);  
                                user.Analytics("PhoneNumber:Bind",1);  
                                user.SetPhoneNumber(fromPhoneNumber);  
                                if(!user.ServerFlexData["claimPhoneNumberReward"].asBool)  
                                {  
                                    user.ServerFlexData["claimPhoneNumberReward"].asBool = true;
                                    
                                    var fd = new FlexData();  
                                    fd["Prizes"]["0"]["Type"].asString = "Chest";  
                                    fd["Prizes"]["0"]["Chest"].asString = "LegendaryKing";  
                                    user.SendInboxMessage(  
                                    user.GetEntity("SetPhoneNumber","ServerNotif")["title"].AsLString.GetValue(user),  
                                    user.GetEntity("SetPhoneNumber","ServerNotif")["desc"].AsLString.GetValue(user),fd);  
                                    Debug.Log("SetPhoneNumber Lenendary King " + user.Id);   
                                }  
                                user.UpdateEntity("Global","GameSetup");  
                            }  
                        }  
                    );

                    }  
                }  
        }  
        );

       //Debug.Log("Verify code:" + code + " from:" + fromPhoneNumber);  
   }  
}

static string FindCodeInMessage(string smsText)  
{  
    if (string.IsNullOrEmpty(smsText))   
        return null;

    string pattern = @"\d{15}"; 

    System.Text.RegularExpressions.Match match = System.Text.RegularExpressions.Regex.Match(smsText, pattern);

    if (match.Success)  
    {  
        return match.Value;  
    }

    return null;  
}  
static  Random rand       = new Random();  
static string GenerateCode()  
{
 
    int codeLength = 15;  
    string code    = "";

    for (int i = 0; i < codeLength; i++)  
    {  
        code += rand.Next(10); // Append a random digit (0-9) to the code  
    }

    return code;  
}


public static string GenerateAuthToken(int length)  
{  
    const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";  
    var token = new char[length];

    for (int i = 0; i < length; i++)  
    {  
        token[i] = chars[rand.Next(chars.Length)];  
    }

    return new string(token);  
}

}