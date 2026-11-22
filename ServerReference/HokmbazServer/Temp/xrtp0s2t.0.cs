using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "Segment:TestLab"
public class SegmentCode
{
    List<string> users = new List<string>() { 
        "6060e33fd06595ca2c29b2e6",//saeed
        //"60d9b296447ee7267bc76a1d",//windows
    };
    public bool IsExist(User user)
    {
        bool inList = users.Contains(user.Id);
        return inList ;
    }

}
}