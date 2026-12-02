using System.Security.Cryptography;
using System.Text;

namespace Shared.Contracts.Seed;

public static class DemoSeedIds
{
    public static Guid Category(string key) => From($"category:{key}");

    public static Guid Dish(string key) => From($"dish:{key}");

    public static Guid Extra(string dishKey, string name) => From($"extra:{dishKey}:{name}");

    public static Guid Customer(int number) => From($"customer:{number}");

    public static Guid Order(int number) => From($"order:{number}");

    public static Guid OrderItem(int orderNumber, int line) => From($"order-item:{orderNumber}:{line}");

    public static Guid OrderItemExtra(int orderNumber, int line, string name) => From($"order-item-extra:{orderNumber}:{line}:{name}");

    public static Guid StatusChange(int orderNumber, int step) => From($"status:{orderNumber}:{step}");

    public static Guid Payment(int orderNumber) => From($"payment:{orderNumber}");

    public static Guid Rating(int orderNumber, Guid dishId) => From($"rating:{orderNumber}:{dishId:N}");

    private static Guid From(string key)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"foodordering-demo:{key}"))[..16];
        hash[6] = (byte)((hash[6] & 0x0F) | 0x30);
        hash[8] = (byte)((hash[8] & 0x3F) | 0x80);
        return new Guid(hash);
    }
}
