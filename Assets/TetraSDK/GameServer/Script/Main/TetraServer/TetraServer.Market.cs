using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Tetra.Core;
using Tetra.Data;
using UnityEditor;
using UnityEngine;

namespace Tetra
{
    public partial class TetraServer
    {
        [System.Serializable]
        public class Market
        {
            public static List<Product> ShopProducts { get; set; }
            [System.Serializable()]
            public class Purchase
            {
                public string OrderId { get; set; }
                public DateTime BeginTime { get; set; }
                public DateTime EndTime { get; set; }
                public FlexData ProductFlexData { get; set; }
                public string ProductId { get; set; }
                public PurchaseState State { get; set; }
                public string PurchaseToken { get; set; }
                public StoreType Store { get; set; }
                public bool Consumed { get; set; }

                public string Zarinpal_link { get; set; }
                public string Payment_link { get; set; }

                public void OpenZarinPal()
                {
                    if (Zarinpal_link != null)
                        Application.OpenURL(Zarinpal_link);
                }

                public bool HasDirectPayment()
                {
                    if (!string.IsNullOrEmpty(Payment_link))
                        return true;
                    else
                        return false;
                }
                public void OpenDirectPaymnet(string callbackUrl = null)
                {
                    if (callbackUrl != null)
                    {
                        string paymentUrl = Payment_link;

                            paymentUrl += "&callbackUrl=" + Uri.EscapeDataString(callbackUrl);

                        Application.OpenURL(paymentUrl);
                    }
                    else
                        Application.OpenURL(Payment_link);
                }

            }

            [System.Serializable()]
            public class Product
            {
                public string ProductId { get; set; }
                public double IRR_Price { get; set; }
                public double Dullers_Price { get; set; }
                public List<KeyEntityData> KeyEntitys { get; set; }

                public Entity GetEntity(string Key)
                {
                    KeyEntityData d = KeyEntitys.Find(i => i.Key.Equals(Key));
                    return Instance._entityes.Find(i => i.name == d.EntityName && i.group == d.EntityGroup);
                }

                public static Product Parse(JObject jObject)
                {
                    Product product = new Product();
                    product.ProductId = (string)jObject["ProductId"];
                    product.IRR_Price = (double)jObject["IRR_Price"];
                    product.Dullers_Price = (double)jObject["Dullers_Price"];

                    product.KeyEntitys = new List<KeyEntityData>();

                    foreach (JObject j in (JArray)jObject["KeyEntitys"])
                        product.KeyEntitys.Add(KeyEntityData.Parse(j));

                    return product;
                }
            }
            public static void PreOrder(Product product, FlexData ProductFlexData, Action<Purchase> OnTaked, Action<string> OnError)
            {
                JObject input = new JObject();
                input["ProductId"] = product.ProductId;
                input["ProductFlexData"] = ProductFlexData.ToJObject().ToString();

                Request("Purchase.PreOrder", input, new Action<ResponseClass>(
                    (ResponseClass response) =>
                    {
                        if ((bool)response.result["Success"])
                        {
                            Purchase p = Parse((JObject)response.result["Order"]);
                            Instance.purchases.Add(p);
                            if (OnTaked != null)
                                OnTaked(p);
                        }
                        else
                        {
                            if (OnError != null)
                                OnError((string)response.result["Error"]);
                        }
                    }
                ));
            }
            public static void ValidPurchase(string OrderId, Action<Purchase> OnSucess, Action<string> OnError)
            {
                ValidPurchase(OrderId, null, OnSucess, OnError);
            }
            public static void ValidPurchase(string OrderId, string MarketPurchaseToken, Action<Purchase> OnSucess, Action<string> OnError)
            {
                JObject input = new JObject();
                input["OrderId"] = OrderId;
                input["MarketPurchaseToken"] = MarketPurchaseToken;

                Request("Purchase.ValidPurchase", input, new Action<ResponseClass>(
                    (ResponseClass response) =>
                    {
                        if ((bool)response.result["Success"])
                        {
                            Purchase p = Parse((JObject)response.result["Order"]);
                            if (OnSucess != null)
                                OnSucess(p);
                        }
                        else
                        {
                            if (OnError != null)
                                OnError((string)response.result["Error"]);
                        }
                    }
                ));
            }
            public static void TransActConsume(string OrderId, Action TransAction)
            {
                JObject input = new JObject();
                input["OrderId"] = OrderId;

                Request("Purchase.Consume", input, new Action<ResponseClass>(
                    (ResponseClass response) =>
                    {

                    }
                ));

                try
                {
                    if (TransAction != null)
                        TransAction();
                }
                catch (Exception e)
                {
                    UnityEngine.Debug.LogError(e);
                }
            }
            public static Purchase Parse(JObject jObject)
            {
                Purchase purchase = new Purchase();

                purchase.OrderId = (string)jObject["OrderId"];
                purchase.BeginTime = (DateTime)jObject["BeginTime"];
                purchase.EndTime = (DateTime)jObject["EndTime"];
                purchase.ProductId = (string)jObject["ProductId"];
                purchase.State = (PurchaseState)Enum.Parse(typeof(PurchaseState), (string)jObject["State"]);
                purchase.PurchaseToken = (string)jObject["PurchaseToken"];
                purchase.Store = (StoreType)Enum.Parse(typeof(StoreType), (string)jObject["Store"]);
                purchase.Consumed = (bool)jObject["Consumed"];
                purchase.Zarinpal_link = (string)jObject["Zarinpal_link"];
                if (jObject["Payment_link"] != null)
                    purchase.Payment_link = (string)jObject["Payment_link"];

                purchase.ProductFlexData = FlexData.Parse(JObject.Parse((string)jObject["ProductFlexData"]));

                return purchase;
            }
        }
    }
}