using System.Security.Cryptography;

namespace ProjectHub.Web.Infrastructure;

public static class InviteCodes
{
    public static string New() => Convert.ToHexString(RandomNumberGenerator.GetBytes(4));
}
