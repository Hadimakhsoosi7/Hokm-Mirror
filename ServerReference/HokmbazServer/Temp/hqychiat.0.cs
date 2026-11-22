using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "Segment:ForceToDirectPayment"
public class SegmentCode
{

    public bool IsExist(User user)
    {
        

        if(user.BuildName == "Anardoni" )
            return true;
        if(user.BuildName == "IApp" )
            return true;
        if(user.BuildName == "Sibche" )
            return true;
        if(user.BuildName == "Direct_Android" )
            return true;
        
        //New added
        if(user.BuildName =="AppStore" &&  (user.Country == "Iran" || user.ServerFlexData["Loc"]["InIran"].asBoolDef(false)))
            return true;
        
        if(user.BuildName =="GP-Iran" && (user.Country == "Iran" || user.ServerFlexData["Loc"]["InIran"].asBoolDef(false)) )
            return true;
        
        /*
        if(  user.BuildName != "HeroCraft_Android" && user.BuildName != "MENA_GoogePlay" )
        {
            var sum = user.GetPurchases().Where( i=> i.DateTime > DateTime.Now.AddDays(-1) ).Sum(i=>i.PriceIRR);
            if(sum > 7900000 )
            {
                //Debug.Log("Force to zarin > 7900000");
                return true;
            }
        }
        */
        //if(user.BuildName == "Myket")
        //  return true;
        //Alternative to zarinpall
        if( user.BuildName  == "Cafebazaar" || user.BuildName  == "Myket" )
        {
           // if( !string.IsNullOrWhiteSpace( user.AcquisitionSource ) && user.AcquisitionSource != "organic" )
           //      return true;
    
            bool state = user.ServerFlexData["Market"]["Init"]["State"].asBool;

            
            if( !state )
                return true;

        }

        
        return false;
    }
}
}