using System.Text;

namespace AutoTrader
{
    /// <summary>
    /// The size limit of one saved string. The game writes the length of each save entry as a signed 16-bit number
    /// without a check, so a string over 32,763 UTF-8 bytes (32,767 minus its own length prefix) makes the save
    /// unloadable. Every string the mod passes to SyncData stays below <see cref="MaxBytes"/>.
    /// </summary>
    public static class SaveStringLimit
    {
        public const int MaxBytes = 30000;

        public static int Bytes(string data)
        {
            return Encoding.UTF8.GetByteCount(data);
        }

        public static bool Fits(string data)
        {
            return Bytes(data) <= MaxBytes;
        }
    }
}
