#line 1 "Webshop"
using System;
using System.Linq;
using System.Collections.Generic;
using TetraEngine.Runtime;
using System.Threading.Tasks;
using TetraEngine.Data;
using Newtonsoft.Json.Linq;
public class Webshop : LiveScript
{

    bool sandbox      = false;
    string merchantId = "87fdebf4-e42c-4c36-9c6a-ac11f5551ddf";

    // Gift message shown in the game panel. Plain text only, short.
    const int MaxGiftMessageLength = 120;
    const int MaxOrderNotes        = 20;

    public static string CleanGiftMessage(string message)
    {
        if (string.IsNullOrWhiteSpace(message)) return "";
        message = message.Replace("<", "").Replace(">", "").Replace("\r", " ").Replace("\n", " ").Trim();
        if (message.Length > MaxGiftMessageLength) message = message.Substring(0, MaxGiftMessageLength);
        return message;
    }

    // Keeps { Gift, Message } per orderId on the receiver until the order is delivered.
    // Economy_Manager (Zarinpal recovery) reads the same key, so keep the shape in sync.
    public static void SaveOrderNote(User user, string orderId, bool isGift, string message)
    {
        JObject notes;
        try { notes = JObject.Parse(user.ServerFlexData["WebShop"]["OrderNotes"].asStringDef("{}")); }
        catch { notes = new JObject(); }

        // C# 5 only (live scripts compile with the .NET 4 csc): no index initializers.
        var note = new JObject();
        note["Gift"]    = isGift;
        note["Message"] = message ?? "";
        notes[orderId]  = note;
        while (notes.Count > MaxOrderNotes)
            notes.Remove(notes.Properties().First().Name);

        user.ServerFlexData["WebShop"]["OrderNotes"].asString = notes.ToString(Newtonsoft.Json.Formatting.None);
    }

    public static void TakeOrderNote(User user, string orderId, out bool isGift, out string message)
    {
        isGift  = false;
        message = "";
        try
        {
            var notes = JObject.Parse(user.ServerFlexData["WebShop"]["OrderNotes"].asStringDef("{}"));
            var note  = notes[orderId] as JObject;
            if (note == null) return;
            isGift  = note["Gift"] != null && note["Gift"].Type == JTokenType.Boolean && (bool)note["Gift"];
            message = note["Message"] != null ? note["Message"].ToString() : "";
            notes.Remove(orderId);
            user.ServerFlexData["WebShop"]["OrderNotes"].asString = notes.ToString(Newtonsoft.Json.Formatting.None);
        }
        catch (Exception e) { Debug.Log("Webshop order note read failed " + orderId + " / " + e.Message); }
    }

    public void WritePurchaseInventory(User toUser, bool isGift, string message, string type, ShopItem item, string sku)
    {

        var current           = toUser.ClientFlexData["Shop"]["ToClaim"].asStringDef("[]");
        JArray array          = JArray.Parse(current);
        FlexData purchaseFlex = new FlexData();

        // Old entries had IsGift=true for every purchase; the game reads "Gift" to tell them apart.
        purchaseFlex["IsGift"].asBool  = isGift;
        purchaseFlex["Gift"].asBool    = isGift;
        purchaseFlex["Message"].asString = message ?? "";
        purchaseFlex["Type"].asString = type;
        purchaseFlex["SKU"].asString = sku;

        for (int i = 0; i < item.subItem.Count; i++)
        {
            purchaseFlex["PurchaseFlexData"]["Items"][i+""].asString = item.subItem[i].ToFlexData().ToJObject().ToString();
        }
        array.Add(purchaseFlex.ToJObject());
        toUser.ClientFlexData["Shop"]["ToClaim"].asString = array.ToString();
    }

    public override void OnStartup()
    {
        Debug.Log("Webshop is started");
        EventManager.OnWebhookPipeline += OnWebhookPipeline;
    }
    public override void OnDestroy()
    {
        Debug.Log("Webshop is OnDestroy");
        EventManager.OnWebhookPipeline -= OnWebhookPipeline;
    }
    async void OnWebhookPipeline(ActionPipeline<WebHookRequest> pipeline)
    {
        //return;
        try
        {
            Debug.Log(pipeline.item.name);
            if( pipeline.item.name == "webshop-get-user")
               {
                   pipeline.Accept();
                   //  pipeline.Pass();
                   var uniqueId = pipeline.item.GetQueryParam("uniqueId");
                   uniqueId     = uniqueId.Trim().TrimStart('#').ToUpper();

                   UserManager.Get_by_uniqueId(uniqueId, (user)=>{
                       if( user != null)
                       {

                           /* if( user.BuildName == "myket" || user.BuildName == "bazaar"  )
                            {
                                pipeline.item.response.status = WebhookResponseStatus.NotFound;
                                 pipeline.item.response.data   = JObject.FromObject( new {error="NotFound",message="خرید تنها برای کاربران وبسایت امکانپذیر است"}).ToString();
                                 pipeline.Pass();
                           }
                             else */
                           {
                                pipeline.item.response.status = WebhookResponseStatus.Ok;
                                pipeline.item.response.data   = JObject.FromObject(new {
                                    nickname = user.Nickname ,
                                    level = user.GetResource("Level"),
                                    iDays =(int)(Time.UtcTime - user.InstallDateTime).TotalDays,
                                    avatar = user.Avatar != null ?user.Avatar.ToJObject().ToString():"",
                                    contain = true,
                                }
                                ).ToString();
                                pipeline.Pass();
                            }

                       }
                       else
                       {
                             pipeline.item.response.status = WebhookResponseStatus.NotFound;
                             pipeline.item.response.data   = JObject.FromObject( new {error="NotFound",message="خرید تنها برای کاربران وبسایت امکانپذیر است"}).ToString();
                             pipeline.Pass();
                       }
                   });
               }
               else
                if( pipeline.item.name == "webshop-data")
               {
                   pipeline.Accept();

                   pipeline.item.response.data   = Newtonsoft.Json.Linq.JObject.FromObject(
                   new {
                       name = "hokmbaz",
                   banner="https://hokmbaz.ir/downloads/banner.jpg",
                   lastVersion = 1.77,
                   iconLink = "https://google.com/icon.png",
                   screenshots = new List<string>(){"https://hokmbaz.ir/downloads/11.jpg","https://hokmbaz.ir/downloads/12.jpg","https://hokmbaz.ir/downloads/13.jpg","https://hokmbaz.ir/downloads/14.jpg","https://hokmbaz.ir/downloads/15.jpg"},
                   description = "بازی حکم باز ",
                   gems        = shopItems }).ToString();

                   pipeline.item.response.status = WebhookResponseStatus.Ok;
                   pipeline.Pass();
               }
               else
                   if( pipeline.item.name == "webshop-sku-detail")
               {
                   var sku = pipeline.item.GetQueryParam("sku");
                   var skuItem  = shopItems.FirstOrDefault(i=>i.sku == sku);
                   if( skuItem == null)
                   {
                       pipeline.Accept();
                       pipeline.item.response.status = WebhookResponseStatus.NotFound;
                       pipeline.item.response.data   = JObject.FromObject( new {error="NotFound",message="محصول یافت نشد"}).ToString();
                       pipeline.Pass();
                   }
                   else
                   {
                       pipeline.Accept();
                       pipeline.item.response.data   = JObject.FromObject(new { item = skuItem}).ToString();
                       pipeline.item.response.status = WebhookResponseStatus.Ok;
                       pipeline.Pass();
                   }
               }
               else
               if( pipeline.item.name == "webshop-begin")
               {
                   pipeline.Accept();
                   var uniqueId = pipeline.item.GetQueryParam("uniqueId");
                   var sku      = pipeline.item.GetQueryParam("sku");
                   var callback = pipeline.item.GetQueryParam("callback");
                   var message  = pipeline.item.GetQueryParam("message");
                   // Optional: the website may send gift=1 for a gift without a message.
                   var giftParam = pipeline.item.GetQueryParam("gift");

                    uniqueId = uniqueId.Trim().TrimStart('#').ToUpper();
                   // return;
                   var skuItem  = shopItems.FirstOrDefault(i=>i.sku == sku);
                   if( skuItem == null)
                   {

                        pipeline.item.response.status = WebhookResponseStatus.NotFound;
                        pipeline.item.response.data   = JObject.FromObject( new {error="NotFound",message=""}).ToString();
                        pipeline.Pass();
                   }
                   else
                   {

                       UserManager.Get_by_uniqueId(uniqueId,async (user)=>{
                           if( user != null)
                           {
                                 Debug.Log("222 " +uniqueId);
                               try
                               {
                                       message = CleanGiftMessage(message);
                                       bool isGift = message.Length > 0 || giftParam == "1" || string.Equals(giftParam, "true", StringComparison.OrdinalIgnoreCase);

                                       var fd = new FlexData();
                                       fd["message"].asString = message;
                                       fd["from"].asString = user.Id;

                                       var p                   = await Purchase.BeginPurchase(user.Id,skuItem.sku,fd,skuItem.price*10,1,"web-site");
                                       // The note only changes the in-game panel text; it must never block a payment.
                                       try { SaveOrderNote(user, p.OrderId, isGift, message); }
                                       catch (Exception noteError) { Debug.Log("Webshop order note save failed " + p.OrderId + " / " + noteError.Message); }

                                       var zarinPalService     = new ZarinpalService();
                                       zarinPalService.Sandbox = sandbox;
                                   zarinPalService.MerchantID = merchantId;

                                   var response = await zarinPalService.CreatePaymentRequest(skuItem.price*10,skuItem.title,callback + "?" + "orderId=" + p.OrderId);
                                       Debug.Log("ACCC "+ callback + " " + response.Status + " " + response.Link);
                                       if( response.Link != null)
                                       {
                                            // Bind this order to the Zarinpal payment, so only this authority can complete it.
                                            p.PurchaseToken = response.Authority;
                                            try { await p.Save(); }
                                            catch (Exception saveError) { Debug.Log("Webshop PurchaseToken save failed " + p.OrderId + " / " + saveError.Message); }

                                            pipeline.item.response.status = WebhookResponseStatus.Ok;

                                            string paymentLink          = response.Link ;
                                            pipeline.item.response.data = JObject.FromObject(new {orderId = p.OrderId, paymentLink=paymentLink}).ToString();
                                        }
                                        else
                                        {
                                            pipeline.item.response.status = WebhookResponseStatus.Error;
                                        }
                                       pipeline.Pass();
                                   }
                                   catch(Exception e)
                                   {
                                       Debug.Error(e);
                                       // Answer the website instead of leaving the request hanging.
                                       pipeline.item.response.status = WebhookResponseStatus.Error;
                                       pipeline.Pass();
                                   }
                           }
                           else
                           {
                             pipeline.item.response.status = WebhookResponseStatus.NotFound;
                             pipeline.item.response.data   = JObject.FromObject( new {error="NotFound",message="خرید تنها برای کاربران وبسایت امکانپذیر است"}).ToString();
                             pipeline.Pass();
                           }
                       });
                    }
               }
                else
               if( pipeline.item.name == "webshop-compeleted")
               {
                   pipeline.Accept();
                   var orderId   = pipeline.item.GetQueryParam("orderId");
                   // Zarinpal returns "Authority"; accept both spellings.
                   var Authority = pipeline.item.GetQueryParam("authority");
                   if( string.IsNullOrEmpty(Authority) )
                       Authority = pipeline.item.GetQueryParam("Authority");
                   var purchase  = await Purchase.GetByOrderIdAsync(orderId);

                   if( purchase != null )
                   {
                       var zarinpalService = new ZarinpalService() { Sandbox = sandbox,MerchantID = merchantId};
                     var paymentResult   = await zarinpalService.VerifyPayment((int)purchase.PriceIRR/10, Authority);
                     if( paymentResult.Status == 100)
                     {
                         UserManager.Get(purchase.AccountId, async (user)=>{
                             if( user == null )
                             {
                                 Debug.Log("Webshop completed: user not found " + purchase.AccountId + " order " + orderId);
                                 pipeline.item.response.status = WebhookResponseStatus.NotFound;
                                 pipeline.Pass();
                                 return;
                             }

                             var sku     = purchase.ProductId;
                             var skuItem = shopItems.FirstOrDefault(i=>i.sku == sku);

                             // Mark the order delivered, so it is never delivered again.
                             purchase.State         = PurchaseState.Valid;
                             purchase.PurchaseToken = Authority;
                             try { await purchase.Save(); }
                             catch (Exception saveError) { Debug.Log("Webshop purchase save failed " + orderId + " / " + saveError.Message); }

                             bool isGift;
                             string giftMessage;
                             TakeOrderNote(user, orderId, out isGift, out giftMessage);

                             WritePurchaseInventory(user,isGift,giftMessage,"Gem",skuItem,sku);
                             Debug.Log("Valid purchase");
                             Debug.Log("Do event");
                             pipeline.item.response.status = WebhookResponseStatus.Ok;
                             pipeline.Pass();
                        });
                     }
                     else
                     {
                        pipeline.item.response.status = WebhookResponseStatus.Ok;
                        pipeline.Pass();
                     }
                        Debug.Log("orderId " + orderId + " Authority " + Authority);
                   }
                   else
                   {
                        pipeline.item.response.status = WebhookResponseStatus.NotFound;
                         pipeline.Pass();
                   }

               }
      }
          catch(Exception e)
      {
          Debug.Error( e);
      }
    }

  public static List<ShopItem> shopItems = new List<ShopItem>(){
      new ShopItem()
      {
          title = "چند غاز اسکناس",
          sku = "gem1",
          // price = 16900,
          price = 12900,
          imgLink = "https://adminpanel.tetrapuzzle.com/1/main/gems/1.png",
          subItem = new List<ShobSubItem>(){ new ShobSubItem(){ type = "gem" ,amount = 15}}

      },
       new ShopItem()
      {
          title = "چند بسته اسکناس",
          sku = "gem2",
          // price = 39900,
          price = 29900,
          imgLink = "https://adminpanel.tetrapuzzle.com/1/main/gems/2.png",
          subItem = new List<ShobSubItem>(){ new ShobSubItem(){ type = "gem" ,amount = 35}}
      },
      new ShopItem()
      {
          title = "یه کیسه اسکناس",
          sku = "gem3",
          // price = 89900,
          price = 69900,
          imgLink = "https://adminpanel.tetrapuzzle.com/1/main/gems/3.png",
          subItem = new List<ShobSubItem>(){ new ShobSubItem(){ type = "gem" ,amount = 80}}
      },
      new ShopItem()
      {
          title = "یه گاری اسکناس",
          sku = "gem4",
          //price = 182900,
          price = 137900,
          imgLink = "https://adminpanel.tetrapuzzle.com/1/main/gems/4.png",
          subItem = new List<ShobSubItem>(){ new ShobSubItem(){ type = "gem" ,amount = 180}}
      },
      new ShopItem()
      {
          title = "یه صندوق اسکناس",
          sku = "gem5",
          //price = 449900,
          price = 337900,
          imgLink = "https://adminpanel.tetrapuzzle.com/1/main/gems/5.png",
          subItem = new List<ShobSubItem>(){ new ShobSubItem(){ type = "gem" ,amount = 400}}
      },
      new ShopItem()
      {
          title = "کوه اسکناس",
          sku = "gem6",
          // price = 899900,
          price = 674900,
          imgLink = "https://adminpanel.tetrapuzzle.com/1/main/gems/6.png",
          subItem = new List<ShobSubItem>(){ new ShobSubItem(){ type = "gem" ,amount = 900}}
      },
  };



  public class ShopData
  {
     public List<ShopItem> shopItems{get;set;}

  }
  public class ShopItem
  {
      public string title{get;set;}
      public string sku{get;set;}
      public int price {get;set;}
      public string imgLink{get;set;}
      public List<ShobSubItem> subItem{get;set;}
  }
  public class ShobSubItem
  {
      public string type{get;set;}
      public int amount{get;set;}

      public string Chest{get;set;}
      public string Card{get;set;}
      public string Sticker{get;set;}
      public string Skin{get;set;}
      public string CardRarity{get;set;}
      public string Character{get;set;}


      public FlexData ToFlexData()
      {
            FlexData f = new FlexData();
            var tType  = type;
            switch(type)
            {
              case "gem":
                tType = "Gem";
                break;
              case "coin":
                tType = "Coin";
                break;
              case "sticker":
                tType = "Sticker";
                break;
              case "skin":
                tType = "Skin";
                break;
              case "cardRarity":
                tType = "CardRarity";
                break;
              case "character":
                tType = "Character";
                break;
              case "card":
                tType = "Card";
                break;
            }
            f["Type"].asString = tType;
            f["Amount"].asInt = amount;

            switch (tType)
            {
              case "Chest":
                f["Chest"].asString = Chest;
                    break;
                  case "Coin":
                  case "Gem":
                    break;
                  case "Card":
                    f["Card"].asString = Card;
                    break;
                  case "Sticker":
                    f["Sticker"].asString = Sticker;
                    break;
                  case "Skin":
                    f["Skin"].asString = Skin;
                    break;
                  case "CardRarity":
                    f["CardRarity"].asString = CardRarity;
                    break;
                  case "Character":
                    f["Character"].asString = Character;
                    break;
            }

            return f;
        }
  }

public class ZarinpalService
{

    public bool Sandbox { get; set; }
    public string MerchantID { get; set; }
    public async Task<CreateRequestResponse> CreatePaymentRequest(int amount, string description, string callbackUrl, string mobile = null)
    {
        var requestData = new RequestDataPro();

        var payload = new
        {
            merchant_id = Sandbox ? "xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx" : MerchantID,
            amount = amount,
            description = description,
            callback_url = callbackUrl,
            metadata = new {}

        };



        requestData.SetBody(payload);
        var url = Sandbox ? "https://sandbox.zarinpal.com/pg/v4/payment/request.json" : "https://payment.zarinpal.com/pg/v4/payment/request.json";

        var result = await HttpRequestPro.PostAsync<ZarinPalRequestResponseModel>(url, requestData);

        var _fResult = new CreateRequestResponse();
        _fResult.Status = result.Data.data.code;
        if (result.Data.data.code == 100)
        {
            if (Sandbox)
                _fResult.Link = "https://sandbox.zarinpal.com/pg/StartPay/"+result.Data.data.authority;
            else
                _fResult.Link = "https://www.zarinpal.com/pg/StartPay/" + result.Data.data.authority;

            _fResult.Authority = result.Data.data.authority;
        }
        Debug.Log(JObject.FromObject( result).ToString());
                //Debug.Log(JObject.FromObject( result).ToString());
        return _fResult;
    }
    public class VerifyPaymentPayload
    {
        public string merchant_id;
        public int amount;
        public string authority;

    }
    public async Task<VerifyResponse> VerifyPayment(int amount, string authority)
    {
        var requestData = new RequestDataPro();

        var payload = new VerifyPaymentPayload()
        {
            merchant_id = Sandbox ? "xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx" : MerchantID,
            amount = amount,
            authority = authority,
        };

        requestData.SetBody(payload);
        var url = Sandbox ? "https://sandbox.zarinpal.com/pg/v4/payment/verify.json" : "https://payment.zarinpal.com/pg/v4/payment/verify.json";

        var result = await HttpRequestPro.PostAsync<ZarinPalVerifyResponseModel>(url, requestData);

        var response = new VerifyResponse();
        response.Status = result.Data.data.code;
        if (result.Data.data.code == 100 || result.Data.data.code == 101)
        {
            response.RefID = result.Data.data.ref_id;
        }

        return response;
    }

    public class ZarinPalRequestResponseModel
    {
        public DataResponse data { get; set; }
    }
    public class ZarinPalVerifyResponseModel
    {
        public VerifyDataResponse data { get; set; }
    }
    public class DataResponse
    {
        public int code { get; set; }
        public string authority { get; set; }
    }
    public class VerifyDataResponse
    {
        public int code { get; set; }
        public long ref_id { get; set; }
    }
    public class CreateRequestResponse
    {
        public bool IsSuccess { get; set; }
        public int Status { get; set; }

        public string Link { get; set; }
        public string Authority { get; set; }

        public string Error { get; set; }
    }
    public class VerifyResponse
    {
        public bool IsSuccess { get; set; }
        public int Status { get; set; }
        public long RefID { get; set; }
    }
}


}