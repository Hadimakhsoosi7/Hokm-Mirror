using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "EntityCode:Manager>SocialMedia"
public class EntityCode
{
    [RPC]
    public void SetSocialMedia(RPCResponse response, User user, string platform, string socialId)
    {
        var result = new FlexData();

        if (platform != "Telegram" && platform != "Instagram" && platform != "Rubika")
        {
            result["success"].asBool = false;
            result["error_message"].asString = "پلتفرم نامعتبر است.";
            
            response.Echo(result); 
            return;
        }

        if (socialId != null && socialId.Length > 50)
        {
            result["success"].asBool = false;
            result["error_message"].asString = "طول آیدی نباید بیشتر از ۵۰ کاراکتر باشد.";
            response.Echo(result);
            return;
        }

        user.ProfileFlexData["SocialMedia"][platform].asString = socialId;
        
        result["success"].asBool = true;
        response.Echo(result);
    }
}
}