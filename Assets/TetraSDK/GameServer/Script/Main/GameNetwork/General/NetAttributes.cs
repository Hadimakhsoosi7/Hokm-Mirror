using System;
namespace Tetra.GameNetwork.General
{
    public class NetPlayer : Attribute
    {
    }
    public class NetRPC : Attribute
    {
    }
    public class NetStart : Attribute
    {

    }
    public class NetFixedUpdate : Attribute
    {
        public int Order { get; set; }
        public NetFixedUpdate() { }
        public NetFixedUpdate(int Order)
        {
            this.Order = Order;
        }
    }
    public class NetViewUpdate : Attribute
    {
        public int Order { get; set; }
        public NetViewUpdate() { }
        public NetViewUpdate(int Order)
        {
            this.Order = Order;
        }
    }
    public class NetDestroy : Attribute
    {

    }
    public class NetChangeOnwer : Attribute
    {

    }
    //public class NetParam : Attribute
    //{
    //    public string OnChangeCallbackMethodName { get; }
    //    public ModificationType Smoothness { get; }
    //    public bool IsAngle { get; }
    //    public NetParam()
    //    {
    //        OnChangeCallbackMethodName = null;
    //    }

    //    public NetParam(string OnChangeCallbackMethodName)
    //    {
    //        this.OnChangeCallbackMethodName = OnChangeCallbackMethodName;
    //        Smoothness = ModificationType.Raw;
    //        IsAngle = false;
    //    }
    //    public NetParam(ModificationType smoothness)
    //    {
    //        this.OnChangeCallbackMethodName = null;
    //        this.Smoothness = smoothness;
    //        IsAngle = false;
    //    }
    //    public NetParam(ModificationType smoothness, bool isAngle)
    //    {
    //        this.OnChangeCallbackMethodName = null;
    //        this.Smoothness = smoothness;
    //        this.IsAngle = isAngle;
    //    }
    //    public NetParam(string OnChangeCallbackMethodName, ModificationType smoothness)
    //    {
    //        this.OnChangeCallbackMethodName = OnChangeCallbackMethodName;
    //        this.Smoothness = smoothness;
    //        IsAngle = false;
    //    }
    //    public NetParam(string OnChangeCallbackMethodName, ModificationType smoothness, bool isAngle)
    //    {
    //        this.OnChangeCallbackMethodName = OnChangeCallbackMethodName;
    //        this.Smoothness = smoothness;
    //        this.IsAngle = isAngle;
    //    }


    //}
    public enum ModificationType
    {
        Raw = 0,
        Linear = 1,
        Angle = 2,
        LinearExtrapolte = 3,
        AngleExtrapolte = 4,

    }
    public class OnChangedParam : Attribute
    {
        public OnChangedParam(string paramName)
        {

        }
    }

    public class AutoBindNetObject : Attribute
    {

    }
}