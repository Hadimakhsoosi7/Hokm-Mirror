public class EntityCode
{
    [RPC]
    public void Get(RPCResponse response, User user)
    {
        var config = user.GetEntity("Settings", "ChatAccess");

        if (config == null)
            throw new InvalidOperationException("ChatAccessConfigMissing");

        var result = new FlexData();

        result["require_verified_phone"].asBool =
            config["RequireVerifiedPhone"].AsBool;

        result["has_verified_phone"].asBool =
            user.IsVerifyPhoneNumber &&
            !string.IsNullOrWhiteSpace(user.PhoneNumber);

        response.Echo(result);
    }
}