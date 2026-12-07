using System;
using System.Linq;
using System.Collections.Generic;
using TetraEngine.Runtime;
using TetraEngine.Data;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq; 
public class LiveLogger : LiveScript 
{
    bool isRun = false; 
    public override void OnStartup()
    {
        Debug.Log("LiveLogger OnStartup");
        isRun = true;
        Loop();
    }
    public override void OnDestroy()
    {
        Debug.Log("LiveLogger OnDestroy");
        isRun = false;
    }
    async void Loop()
    {
        while(isRun)
        {
            try 
            {
                if( Server.IsMaster)
                    Process();
            }
            catch(Exception e)
            {
                Debug.Error(e);
            }
            await Task.Delay(10000);
        }
    }
    void Process()
    {
        //Debug.Log("Test");
        Analytics.AddRecord("online","concurrent",UserManager.Online);
    }
}