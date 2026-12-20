// 0.6.0 task D/E. A game-free reader of the vanilla `items` byte array (Inventory.Save / ItemDrop.ItemData.Save, read in
// decomp/Inventory.cs 835-843 and decomp/ItemDrop.cs 465-519, [game code]). Used by the backup journal to count stacks and by
// tools/sstruct-backup-read to print a copy's contents with no game and no mod. It READS only; the mod never writes items itself.
// Layout (version >= 108 "Smaller"): int32 version; uint16 count; per item: int32 durability*100; byte x; byte y; byte worldLevel;
// byte flags (1 pickedUp, 2 equipped, 4 quality, 8 stack, 16 variant, 32 crafter, 64 prefab hash, 128 customData);
// [uint16 quality] [uint16 stack] [int32 variant] [int64 crafterID, string crafterName] [int32 prefab hash] [numItems + key/value
// strings]; byte cheat flags (version >= 109). Strings are BinaryWriter strings (7-bit length prefix, UTF-8). numItems is 1 byte
// below 128, else 2 bytes with the high bit set (ZPackage.WriteNumItems).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace StorageStructures.Logic
{
    public sealed class ItemRecord
    {
        public int DurabilityHundredths, X, Y, WorldLevel, Quality = 1, Stack = 1, Variant, PrefabHash;
        public long CrafterId;
        public string CrafterName = "";
        public bool PickedUp, Equipped, Cheated;
        public List<KeyValuePair<string, string>> Custom = new List<KeyValuePair<string, string>>();
        public int Offset, Length;   // the record's raw byte slice in the source array (for Repack: bytes are copied, never re-encoded)
    }

    public sealed class ItemList
    {
        public int Version;
        public List<ItemRecord> Items = new List<ItemRecord>();
        public int Stacks => Items.Count;
        public long Units { get { long n = 0; foreach (var i in Items) n += i.Stack; return n; } }
    }

    public static class ItemBytes
    {
        public const int MinReadable = 108;   // Version.Item.Smaller: the compact layout above (older worlds were converted by the game)

        // Parses the whole array; throws InvalidDataException on a truncated or unknown layout (never guesses).
        public static ItemList Parse(byte[] bytes)
        {
            if (bytes == null) throw new InvalidDataException("no item bytes");
            using (var ms = new MemoryStream(bytes))
            using (var r = new BinaryReader(ms, Encoding.UTF8))
            {
                var list = new ItemList();
                try
                {
                    list.Version = r.ReadInt32();
                    if (list.Version < MinReadable) throw new InvalidDataException($"item format {list.Version} is older than {MinReadable}; not readable here");
                    int count = r.ReadUInt16();
                    for (int i = 0; i < count; i++)
                    {
                        int start = (int)ms.Position;
                        var it = ReadItem(r, list.Version);
                        it.Offset = start; it.Length = (int)ms.Position - start;
                        list.Items.Add(it);
                    }
                }
                catch (EndOfStreamException) { throw new InvalidDataException($"truncated item bytes after {list.Items.Count} items ({bytes.Length} bytes)"); }
                if (ms.Position != ms.Length) throw new InvalidDataException($"{ms.Length - ms.Position} trailing bytes after the items");
                return list;
            }
        }

        static ItemRecord ReadItem(BinaryReader r, int version)
        {
            var it = new ItemRecord { DurabilityHundredths = r.ReadInt32(), X = r.ReadByte(), Y = r.ReadByte(), WorldLevel = r.ReadByte() };
            int f = r.ReadByte();
            it.PickedUp = (f & 1) != 0;
            it.Equipped = (f & 2) != 0;
            if ((f & 4) != 0) it.Quality = r.ReadUInt16();
            if ((f & 8) != 0) it.Stack = r.ReadUInt16();
            if ((f & 16) != 0) it.Variant = r.ReadInt32();
            if ((f & 32) != 0) { it.CrafterId = r.ReadInt64(); it.CrafterName = r.ReadString(); }
            if ((f & 64) != 0) it.PrefabHash = r.ReadInt32();
            int n = (f & 128) != 0 ? ReadNumItems(r) : 0;
            for (int i = 0; i < n; i++) it.Custom.Add(new KeyValuePair<string, string>(r.ReadString(), r.ReadString()));
            if (version >= 109 || version == 107) it.Cheated = (r.ReadByte() & 1) != 0;
            return it;
        }

        static int ReadNumItems(BinaryReader r)
        {
            int n = r.ReadByte();
            if ((n & 0x80) != 0) n = ((n & 0x7F) << 8) | r.ReadByte();
            return n;
        }

        // Split one `items` array into several, each holding at most `slots` items laid out `width` wide, top-left first. Every record's
        // bytes are copied verbatim (custom data, crafter, unknown future fields included); only the two grid-position bytes (offsets
        // 4 and 5 of a record: int32 durability, then byte x, byte y) are rewritten. Used by sstruct_spill / sstruct_evacuate to pack
        // a building's contents into vanilla crates. Throws on an unreadable source (Parse).
        public static List<byte[]> Repack(byte[] source, int slots, int width)
        {
            if (slots < 1) throw new ArgumentOutOfRangeException(nameof(slots));
            if (width < 1) throw new ArgumentOutOfRangeException(nameof(width));
            var list = Parse(source);
            var result = new List<byte[]>();
            for (int at = 0; at < list.Items.Count; at += slots)
            {
                int n = Math.Min(slots, list.Items.Count - at);
                using (var ms = new MemoryStream())
                using (var w = new BinaryWriter(ms))
                {
                    w.Write(list.Version);
                    w.Write((ushort)n);
                    for (int i = 0; i < n; i++)
                    {
                        var it = list.Items[at + i];
                        var slice = new byte[it.Length];
                        Buffer.BlockCopy(source, it.Offset, slice, 0, it.Length);
                        slice[4] = (byte)(i % width);
                        slice[5] = (byte)(i / width);
                        w.Write(slice);
                    }
                    result.Add(ms.ToArray());
                }
            }
            return result;
        }

        // Rows the items occupy (highest grid y + 1); 0 when empty.
        public static int RowsUsed(ItemList list)
        {
            int rows = 0;
            foreach (var it in list.Items) rows = Math.Max(rows, it.Y + 1);
            return rows;
        }

        // The game's string hash (StringExtensionMethods.GetStableHashCode), for the reader tool's name table lookups.
        public static int StableHash(string s)
        {
            unchecked
            {
                int a = 5381, b = a;
                for (int i = 0; i < s.Length && s[i] != '\0'; i += 2)
                {
                    a = ((a << 5) + a) ^ s[i];
                    if (i == s.Length - 1 || s[i + 1] == '\0') break;
                    b = ((b << 5) + b) ^ s[i + 1];
                }
                return a + b * 1566083941;
            }
        }

        // One readable line per item, prefab name from `names` when known.
        public static string Describe(ItemRecord it, IDictionary<int, string> names)
        {
            string name = names != null && names.TryGetValue(it.PrefabHash, out var n) ? n : "#" + it.PrefabHash;
            var sb = new StringBuilder();
            sb.Append($"({it.X},{it.Y}) {name} x{it.Stack}");
            if (it.Quality != 1) sb.Append($" q{it.Quality}");
            if (it.Variant != 0) sb.Append($" variant {it.Variant}");
            if (it.DurabilityHundredths != 0) sb.Append($" durability {it.DurabilityHundredths / 100.0:0.##}");
            if (it.CrafterId != 0) sb.Append($" by {it.CrafterName} ({it.CrafterId})");
            if (it.WorldLevel != 0) sb.Append($" world level {it.WorldLevel}");
            if (it.Cheated) sb.Append(" cheated");
            foreach (var kv in it.Custom) sb.Append($" [{kv.Key}={kv.Value}]");
            return sb.ToString();
        }
    }
}
