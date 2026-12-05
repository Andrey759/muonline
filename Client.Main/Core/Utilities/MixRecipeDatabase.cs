using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Client.Data;
using Client.Main;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Data;
using Microsoft.Extensions.Logging;

namespace Client.Main.Core.Utilities
{
    public enum MixInventoryType
    {
        GoblinNormal = 0,
        GoblinChaosItem = 1,
        GoblinAdd380 = 2,
        CastleSenior = 3,
        Trainer = 4,
        Osbourne = 5,
        Jerridon = 6,
        Elpis = 7,
        ChaosCard = 8,
        CherryBlossom = 9,
        ExtractSeed = 10,
        SeedSphere = 11,
        AttachSocket = 12,
        DetachSocket = 13,
    }

    public enum MixRateOp
    {
        Number = 0,
        Add = 1,
        Sub = 2,
        Mul = 3,
        Div = 4,
        Lp = 5,
        Rp = 6,
        Int = 7,

        MaxRate = 32,
        Item = 33,
        Wing = 34,
        Excellent = 35,
        Equip = 36,
        Set = 37,
        Level1 = 38,
        NonJewelItem = 39,

        LuckOpt = 64
    }

    [Flags]
    public enum MixSpecialItem
    {
        None = 0,
        Excellent = 1,
        Add380Item = 2,
        SetItem = 4,
        Harmony = 8,
        SocketItem = 16,
    }

    public readonly record struct MixRateToken(MixRateOp Op, float Value);

    public readonly record struct MixRecipeItem(
        short TypeMin,
        short TypeMax,
        int LevelMin,
        int LevelMax,
        int OptionMin,
        int OptionMax,
        int DurabilityMin,
        int DurabilityMax,
        int CountMin,
        int CountMax,
        MixSpecialItem SpecialItem);

    public sealed record MixRecipe
    {
        public int MixIndex { get; init; }
        public int MixId { get; init; }
        public int[] NameTextKeys { get; init; } = new int[3];
        public int[] DescTextKeys { get; init; } = new int[3];
        public int[] AdviceTextKeys { get; init; } = new int[3];
        public int Width { get; init; }
        public int Height { get; init; }
        public int RequiredLevel { get; init; }
        public char RequiredZenType { get; init; }
        public uint RequiredZen { get; init; }
        public int NumRateData { get; init; }
        public MixRateToken[] RateTokens { get; init; } = new MixRateToken[32];
        public int MaxSuccessRate { get; init; }
        public char MixOption { get; init; }
        public char CharmOption { get; init; }
        public char ChaosCharmOption { get; init; }
        public MixRecipeItem[] Sources { get; init; } = new MixRecipeItem[8];
        public int NumSources { get; init; }
    }

    public sealed class ChaosMixEvaluation
    {
        public MixRecipe CurrentRecipe { get; init; }
        public MixRecipe MostSimilarRecipe { get; init; }
        public int SuccessRate { get; init; }
        public uint RequiredZen { get; init; }
    }

    public static class MixRecipeDatabase
    {
        private const int MaxMixTypes = 14;
        private const int RecipeSizeBytes = 656;

        private static readonly ILogger s_logger = MuGame.AppLoggerFactory?.CreateLogger("MixRecipeDatabase");

        private sealed class MixDatabaseState
        {
            public IReadOnlyList<MixRecipe>[] RecipesByType { get; init; }
        }

        private static readonly Lazy<MixDatabaseState> s_state = new(LoadInternal, isThreadSafe: true);

        public static IReadOnlyList<MixRecipe> GetRecipes(MixInventoryType type)
        {
            var list = s_state.Value.RecipesByType[(int)type];
            return list ?? Array.Empty<MixRecipe>();
        }

        public static IReadOnlyList<MixRecipe> GetChaosMachineRecipes()
        {
            // Chaos Goblin uses the first three mix groups.
            return GetRecipes(MixInventoryType.GoblinNormal)
                .Concat(GetRecipes(MixInventoryType.GoblinChaosItem))
                .Concat(GetRecipes(MixInventoryType.GoblinAdd380))
                .ToList();
        }

        public static ChaosMixEvaluation EvaluateChaosMachine(IReadOnlyList<InventoryItem> items)
        {
            var recipes = GetChaosMachineRecipes();
            if (recipes.Count == 0)
            {
                return new ChaosMixEvaluation();
            }

            var mixItems = BuildMixItems(items);

            // 1) Exact match. Several recipes can match the same items (item +9 with Chaos, Bless and Soul fits both
            //    "+10 item" and "Chaos Weapon / 1st Wings"), so the most specific one wins, not the first in mix.bmd.
            MixRecipe best = null;
            long bestSlack = long.MaxValue;
            foreach (var recipe in recipes)
            {
                if (IsExcludedByChaosWeapon(recipe, mixItems) || IsIncompleteFruitSet(recipe, mixItems) || IsLuckForLuckyItem(recipe, mixItems))
                {
                    continue;
                }

                ResetTestCounts(mixItems);
                if (CheckRecipeSub(recipe, mixItems, out _))
                {
                    long slack = RecipeSlack(recipe);
                    if (slack < bestSlack)
                    {
                        best = recipe;
                        bestSlack = slack;
                    }
                }
            }

            if (best != null)
            {
                ResetTestCounts(mixItems);
                CheckRecipeSub(best, mixItems, out var evalState);
                var successRate = CalcMixRate(best, mixItems, evalState);
                var requiredZen = CalcRequiredZen(best, successRate);
                if (best.MixId == FruitMixId)
                {
                    requiredZen *= (uint)Math.Max(1, CountOf(mixItems, JewelOfCreationType));
                }

                return new ChaosMixEvaluation
                {
                    CurrentRecipe = best,
                    MostSimilarRecipe = best,
                    SuccessRate = successRate,
                    RequiredZen = requiredZen
                };
            }

            // 2) Similar recipe (best effort). An empty box has no similar recipe: otherwise the one with the
            //    fewest ingredients would be shown as a hint.
            ResetTestCounts(mixItems);
            var similar = mixItems.Count > 0 ? FindMostSimilarRecipe(recipes, mixItems) : null;
            return new ChaosMixEvaluation
            {
                CurrentRecipe = null,
                MostSimilarRecipe = similar,
                SuccessRate = 0,
                RequiredZen = 0
            };
        }

        // ─────────────────────────── Parsing ───────────────────────────

        private static MixDatabaseState LoadInternal()
        {
            var recipesByType = new IReadOnlyList<MixRecipe>[MaxMixTypes];
            for (int i = 0; i < recipesByType.Length; i++)
            {
                recipesByType[i] = Array.Empty<MixRecipe>();
            }


            try
            {
                using var stream = EmbeddedS6Data.Open("mix.bmd");

                using var br = new BinaryReader(stream);

                byte[] headerEnc = br.ReadBytes(sizeof(int) * MaxMixTypes);
                if (headerEnc.Length != sizeof(int) * MaxMixTypes)
                {
                    s_logger?.LogWarning("mix.bmd header too short: {Len}", headerEnc.Length);
                    return new MixDatabaseState { RecipesByType = recipesByType };
                }

                byte[] header = BuxCryptor.Convert(headerEnc);
                int[] counts = new int[MaxMixTypes];
                for (int i = 0; i < counts.Length; i++)
                {
                    counts[i] = BitConverter.ToInt32(header, i * 4);
                }

                long expectedSize = (sizeof(int) * MaxMixTypes) + (counts.Sum(c => Math.Max(0, c)) * RecipeSizeBytes);
                if (stream.CanSeek && stream.Length != expectedSize)
                {
                    s_logger?.LogWarning("mix.bmd size mismatch. Expected {Expected} bytes, actual {Actual} bytes.", expectedSize, stream.Length);
                }

                for (int mixType = 0; mixType < MaxMixTypes; mixType++)
                {
                    int count = counts[mixType];
                    if (count <= 0)
                    {
                        recipesByType[mixType] = Array.Empty<MixRecipe>();
                        continue;
                    }

                    var list = new List<MixRecipe>(count);
                    for (int i = 0; i < count; i++)
                    {
                        byte[] recEnc = br.ReadBytes(RecipeSizeBytes);
                        if (recEnc.Length != RecipeSizeBytes)
                        {
                            s_logger?.LogWarning("mix.bmd truncated while reading recipe. mixType={MixType}, idx={Idx}, got={Len}.", mixType, i, recEnc.Length);
                            break;
                        }

                        byte[] rec = BuxCryptor.Convert(recEnc);
                        list.Add(ParseRecipe(rec));
                    }

                    recipesByType[mixType] = list;
                }
            }
            catch (Exception ex)
            {
                s_logger?.LogError(ex, "Error while loading mix.bmd.");
                return new MixDatabaseState { RecipesByType = recipesByType };
            }

            AddPersonalRecipes(recipesByType);
            s_logger?.LogInformation("Loaded mix.bmd recipes: {Counts}", string.Join(",", recipesByType.Select(l => l?.Count ?? 0)));
            return new MixDatabaseState { RecipesByType = recipesByType };
        }

        // ─────────────────────────── Personal server recipes ───────────────────────────

        /// <summary>Mix id of the personal server's fruit type change: fruit + Jewel of Chaos gives a fruit of another type.</summary>
        public const int PersonalMixIdFruitTypeChange = 200;

        /// <summary>Mix id of the personal server's change of the regular option type of wings (Jewel of Life + Jewel of Chaos).</summary>
        public const int PersonalMixIdWingOptionChange = 201;

        /// <summary>Mix id of the personal server's change of the excellent option of wings (Jewel of Creation + Jewel of Chaos).</summary>
        public const int PersonalMixIdWingExcellentOptionChange = 202;

        /// <summary>Mix id of the personal server's mix which adds luck to an item.</summary>
        public const int PersonalMixIdAddLuck = 203;

        /// <summary>Names of the personal server's mixes, which the packet enum doesn't know.</summary>
        public static readonly IReadOnlyDictionary<int, string> PersonalMixNames = new Dictionary<int, string>
        {
            [PersonalMixIdFruitTypeChange] = "Fruit Type Change",
            [PersonalMixIdWingOptionChange] = "Wing Option Change",
            [PersonalMixIdWingExcellentOptionChange] = "Wing Excellent Option Change",
            [PersonalMixIdAddLuck] = "Add Luck",
        };

        private const short FruitType = (13 * 512) + 15;
        private const short JewelOfLifeType = (14 * 512) + 16;
        private const short PackedJewelOfBlessType = (12 * 512) + 30;
        private const short PackedJewelOfSoulType = (12 * 512) + 31;

        /// <summary>The 2nd and 3rd wings and the Cape of Fighter, which have several types of the regular option.</summary>
        private static readonly (short Min, short Max)[] s_wingsWithOptionTypes =
        {
            ((12 * 512) + 3, (12 * 512) + 6),
            ((12 * 512) + 36, (12 * 512) + 40),
            ((12 * 512) + 42, (12 * 512) + 43),
            ((12 * 512) + 49, (12 * 512) + 50),
        };

        /// <summary>The wings with excellent wing options: the ones above and the Cape of Lord.</summary>
        private static readonly (short Min, short Max)[] s_wingsWithExcellentOptions =
            s_wingsWithOptionTypes.Append(((short)((13 * 512) + 30), (short)((13 * 512) + 30))).ToArray();

        /// <summary>The items which can get luck: equipment and all wings (the small wings have no options).</summary>
        private static readonly (short Min, short Max)[] s_itemsWithLuck =
        {
            (0, (11 * 512) + 511),
            ((12 * 512) + 0, (12 * 512) + 6),
            ((12 * 512) + 36, (12 * 512) + 43),
            ((12 * 512) + 49, (12 * 512) + 50),
            ((13 * 512) + 30, (13 * 512) + 30),
        };

        /// <summary>
        /// Adds the mixes of the personal server (same numbers, ingredients, chance and zen as its chaos machine
        /// crafting), so the chaos machine shows them like the mixes from mix.bmd.
        /// </summary>
        private static void AddPersonalRecipes(IReadOnlyList<MixRecipe>[] recipesByType)
        {
            var recipes = new List<MixRecipe>
            {
                CreatePersonalRecipe(10_000, PersonalMixIdFruitTypeChange, 1_000_000, One(FruitType), One(JewelOfChaosType)),
            };

            foreach (var (min, max) in s_wingsWithOptionTypes)
            {
                // The wings need a regular option (option +4 or more), its type changes and its level stays.
                var wings = new MixRecipeItem(min, max, 0, 15, 4, 255, 0, 255, 1, 1, MixSpecialItem.None);
                recipes.Add(CreatePersonalRecipe(10_000 + recipes.Count, PersonalMixIdWingOptionChange, 5_000_000, wings, One(JewelOfLifeType), One(JewelOfChaosType)));
            }

            foreach (var (min, max) in s_wingsWithExcellentOptions)
            {
                var wings = new MixRecipeItem(min, max, 0, 15, 0, 255, 0, 255, 1, 1, MixSpecialItem.None);
                recipes.Add(CreatePersonalRecipe(10_000 + recipes.Count, PersonalMixIdWingExcellentOptionChange, 10_000_000, wings, One(JewelOfCreationType), One(JewelOfChaosType)));
            }

            foreach (var (min, max) in s_itemsWithLuck)
            {
                // Packed jewels of level 0 are 10 jewels.
                var item = new MixRecipeItem(min, max, 0, 15, 0, 255, 0, 255, 1, 1, MixSpecialItem.None);
                var packedBless = One(PackedJewelOfBlessType) with { LevelMax = 0 };
                var packedSoul = One(PackedJewelOfSoulType) with { LevelMax = 0 };
                recipes.Add(CreatePersonalRecipe(10_000 + recipes.Count, PersonalMixIdAddLuck, 10_000_000, item, packedBless, packedSoul, One(JewelOfLifeType), One(JewelOfCreationType), One(JewelOfChaosType)));
            }

            int index = (int)MixInventoryType.GoblinNormal;
            recipesByType[index] = (recipesByType[index] ?? Array.Empty<MixRecipe>()).Concat(recipes).ToList();
        }

        private static MixRecipeItem One(short type) => new(type, type, 0, 255, 0, 255, 0, 255, 1, 1, MixSpecialItem.None);

        /// <summary>Creates a mix of the personal server which always succeeds and costs a fixed amount of zen.</summary>
        private static MixRecipe CreatePersonalRecipe(int mixIndex, int mixId, uint zen, params MixRecipeItem[] ingredients)
        {
            var sources = new MixRecipeItem[8];
            Array.Copy(ingredients, sources, ingredients.Length);
            var tokens = new MixRateToken[32];
            tokens[0] = new MixRateToken(MixRateOp.Number, 100);

            return new MixRecipe
            {
                MixIndex = mixIndex,
                MixId = mixId,
                Width = 1,
                Height = 1,
                RequiredZenType = 'A',
                RequiredZen = zen,
                NumRateData = 1,
                RateTokens = tokens,
                MaxSuccessRate = 100,
                Sources = sources,
                NumSources = ingredients.Length,
            };
        }

        /// <summary>
        /// The wings mixes of the personal server (mix id → cap, and a divisor of the rate formula in mix.bmd with its
        /// new value): all of them can reach 100 %, the ancient items of the 3rd wings stage 1 count 1 % per 100,000
        /// of their price (mix.bmd: 300,000), the excellent items of stage 2 1 % per 2,000,000 (mix.bmd: 3,000,000).
        /// </summary>
        private static readonly Dictionary<int, (int MaxRate, float OldDivisor, float NewDivisor)> s_wingMixes = new()
        {
            [7] = (100, 0, 0),
            [24] = (100, 0, 0),
            [38] = (100, 300_000, 100_000),
            [39] = (100, 3_000_000, 2_000_000),
        };

        private static MixRecipe ParseRecipe(byte[] data)
        {
            using var ms = new MemoryStream(data, writable: false);
            using var br = new BinaryReader(ms);

            var recipe = new MixRecipe
            {
                MixIndex = br.ReadInt32(),
                MixId = br.ReadInt32()
            };

            for (int i = 0; i < 3; i++) recipe.NameTextKeys[i] = br.ReadInt32();
            for (int i = 0; i < 3; i++) recipe.DescTextKeys[i] = br.ReadInt32();
            for (int i = 0; i < 3; i++) recipe.AdviceTextKeys[i] = br.ReadInt32();

            recipe = recipe with
            {
                Width = br.ReadInt32(),
                Height = br.ReadInt32(),
                RequiredLevel = br.ReadInt32(),
                RequiredZenType = (char)br.ReadByte()
            };

            br.ReadBytes(3); // padding

            recipe = recipe with
            {
                RequiredZen = br.ReadUInt32(),
                NumRateData = br.ReadInt32()
            };

            var tokens = new MixRateToken[32];
            for (int i = 0; i < 32; i++)
            {
                var op = (MixRateOp)br.ReadInt32();
                float value = br.ReadSingle();
                tokens[i] = new MixRateToken(op, value);
            }

            recipe = recipe with { RateTokens = tokens };

            int maxSuccessRate = br.ReadInt32();
            byte mixOption = br.ReadByte();
            byte charmOption = br.ReadByte();
            byte chaosCharmOption = br.ReadByte();
            br.ReadByte(); // padding

            var sources = new MixRecipeItem[8];
            for (int i = 0; i < sources.Length; i++)
            {
                short typeMin = br.ReadInt16();
                short typeMax = br.ReadInt16();
                int levelMin = br.ReadInt32();
                int levelMax = br.ReadInt32();
                int optMin = br.ReadInt32();
                int optMax = br.ReadInt32();
                int duraMin = br.ReadInt32();
                int duraMax = br.ReadInt32();
                int countMin = br.ReadInt32();
                int countMax = br.ReadInt32();
                var special = (MixSpecialItem)br.ReadUInt32();

                sources[i] = new MixRecipeItem(typeMin, typeMax, levelMin, levelMax, optMin, optMax, duraMin, duraMax, countMin, countMax, special);
            }

            int numSources = br.ReadInt32();

            if (recipe.MixId == FruitMixId)
            {
                // This server mixes several fruits at once (a Jewel of Creation and a Jewel of Chaos per fruit) and
                // still accepts further Jewels of Chaos. Its fruit mix always succeeds, mix.bmd caps it at 90 %.
                maxSuccessRate = FruitSuccessRate;
                for (int i = 0; i < sources.Length; i++)
                {
                    if (sources[i].TypeMin == JewelOfCreationType && sources[i].TypeMax == JewelOfCreationType)
                    {
                        sources[i] = sources[i] with { CountMax = MaxFruitSets };
                    }
                    else if (sources[i].TypeMin == JewelOfChaosType && sources[i].TypeMax == JewelOfChaosType)
                    {
                        sources[i] = sources[i] with { CountMax = MaxFruitSets * 2 };
                    }
                }
            }

            if (s_wingMixes.TryGetValue(recipe.MixId, out var wingMix))
            {
                maxSuccessRate = wingMix.MaxRate;
                for (int i = 0; i < tokens.Length; i++)
                {
                    if (wingMix.OldDivisor > 0 && tokens[i].Op == MixRateOp.Number && tokens[i].Value == wingMix.OldDivisor)
                    {
                        tokens[i] = tokens[i] with { Value = wingMix.NewDivisor };
                    }
                }
            }

            if (s_upgradeBaseRates.ContainsKey(recipe.MixId))
            {
                // This server allows several Jewels of Chaos for the +10 to +15 upgrades (see CalcMixRate).
                for (int i = 0; i < sources.Length; i++)
                {
                    if (sources[i].TypeMin == JewelOfChaosType && sources[i].TypeMax == JewelOfChaosType)
                    {
                        sources[i] = sources[i] with { CountMax = MaxChaosJewelsForUpgrade };
                    }
                }
            }

            return recipe with
            {
                MaxSuccessRate = maxSuccessRate,
                MixOption = (char)mixOption,
                CharmOption = (char)charmOption,
                ChaosCharmOption = (char)chaosCharmOption,
                Sources = sources,
                NumSources = numSources
            };
        }

        // ──────────────────────── Evaluation ─────────────────────────

        private sealed class MixEvalState
        {
            public bool FindLuck;

            // Sums of item prices: a few highly upgraded items are worth more than uint.MaxValue together.
            public ulong TotalItemValue;
            public ulong ExcellentItemValue;
            public ulong EquipmentItemValue;
            public ulong WingItemValue;
            public ulong SetItemValue;
            public ulong TotalNonJewelItemValue;
            public int FirstItemLevel;
        }

        private sealed class MixItem
        {
            public short Type;
            public int Level;
            public int Option;
            public int Durability;
            public int Count;
            public int TestCount;
            public MixSpecialItem SpecialItem;
            public bool IsCharmItem;
            public bool IsChaosCharmItem;
            public bool IsJewelItem;
            public bool MixLuck;
            public bool IsEquipment;
            public bool IsWing;
            public uint MixValue;
            public InventoryItem SourceItem;
        }

        private static readonly Lazy<HashSet<short>> s_wingTypes = new(() =>
        {
            try
            {
                return ItemDatabase.GetWings()
                    .Select(d => (short)((d.Group * 512) + d.Id))
                    .ToHashSet();
            }
            catch
            {
                return new HashSet<short>();
            }
        });

        private static List<MixItem> BuildMixItems(IReadOnlyList<InventoryItem> items)
        {
            var list = new List<MixItem>(items?.Count ?? 0);
            if (items == null)
            {
                return list;
            }

            foreach (var it in items)
            {
                if (it?.Definition == null)
                {
                    continue;
                }

                short type = (short)((it.Definition.Group * 512) + it.Definition.Id);
                bool canStack = it.Definition.BaseDurability == 0 && it.Definition.MagicDurability == 0;
                int count = canStack ? Math.Max(0, it.Durability) : 1;

                var special = MixSpecialItem.None;
                if (it.Details.IsExcellent) special |= MixSpecialItem.Excellent;
                if (it.Details.IsAncient) special |= MixSpecialItem.SetItem;
                if (it.Definition.RequiredLevel >= 380) special |= MixSpecialItem.Add380Item;

                bool isJewel = it.Definition.IsJewel();
                bool isEquipment = it.Definition.Group <= 11;
                bool isWing = s_wingTypes.Value.Contains(type);
                bool isCharm = it.Definition.Group == 14 && it.Definition.Id == 53;
                bool isChaosCharm = it.Definition.Group == 14 && it.Definition.Id == 96;

                list.Add(new MixItem
                {
                    SourceItem = it,
                    Type = type,
                    Level = it.Details.Level,
                    Option = it.Details.OptionLevel * 4,
                    Durability = it.Durability,
                    Count = count,
                    TestCount = count,
                    SpecialItem = special,
                    IsJewelItem = isJewel,
                    IsEquipment = isEquipment,
                    IsWing = isWing,
                    IsCharmItem = isCharm,
                    IsChaosCharmItem = isChaosCharm,
                    MixLuck = it.Details.HasLuck,
                    MixValue = EvaluateMixItemValue(type, it)
                });
            }

            return list;
        }

        private static void ResetTestCounts(List<MixItem> items)
        {
            if (items == null) return;
            for (int i = 0; i < items.Count; i++)
            {
                items[i].TestCount = items[i].Count;
            }
        }

        private static bool IsOptionItem(in MixRecipeItem item) => item.CountMin == 0;

        private static bool CheckItem(in MixRecipeItem recipeItem, MixItem source)
        {
            if (recipeItem.TypeMin <= source.Type && recipeItem.TypeMax >= source.Type &&
                recipeItem.LevelMin <= source.Level && recipeItem.LevelMax >= source.Level &&
                recipeItem.DurabilityMin <= source.Durability && recipeItem.DurabilityMax >= source.Durability &&
                recipeItem.OptionMin <= source.Option && recipeItem.OptionMax >= source.Option &&
                (recipeItem.SpecialItem & MixSpecialItem.Excellent) <= (source.SpecialItem & MixSpecialItem.Excellent) &&
                (recipeItem.SpecialItem & MixSpecialItem.Add380Item) <= (source.SpecialItem & MixSpecialItem.Add380Item) &&
                (recipeItem.SpecialItem & MixSpecialItem.SetItem) <= (source.SpecialItem & MixSpecialItem.SetItem) &&
                (recipeItem.SpecialItem & MixSpecialItem.Harmony) <= (source.SpecialItem & MixSpecialItem.Harmony) &&
                (recipeItem.SpecialItem & MixSpecialItem.SocketItem) <= (source.SpecialItem & MixSpecialItem.SocketItem))
            {
                return true;
            }
            return false;
        }

        private static bool CheckRecipeSub(MixRecipe recipe, List<MixItem> mixItems, out MixEvalState state)
        {
            state = new MixEvalState();
            if (recipe == null) return false;

            bool bFind = false;
            int[] recipeTest = new int[8];

            for (int j = 0; j < recipe.NumSources && j < recipe.Sources.Length; j++)
            {
                var sourceReq = recipe.Sources[j];
                if (!IsOptionItem(sourceReq))
                {
                    bFind = false;
                }

                for (int i = 0; i < mixItems.Count; i++)
                {
                    var src = mixItems[i];
                    if (CheckItem(sourceReq, src) && src.TestCount > 0 &&
                        sourceReq.CountMax >= recipeTest[j] + src.TestCount)
                    {
                        if (src.TestCount >= sourceReq.CountMax)
                        {
                            recipeTest[j] += sourceReq.CountMax;
                            src.TestCount -= sourceReq.CountMax;
                        }
                        else
                        {
                            recipeTest[j] += src.TestCount;
                            src.TestCount = 0;
                        }

                        bFind = true;

                        if (j == 0)
                        {
                            state.FirstItemLevel = src.Level;
                        }
                    }
                }

                if (!bFind || sourceReq.CountMin > recipeTest[j])
                {
                    return false;
                }
            }

            for (int i = 0; i < mixItems.Count; i++)
            {
                if (mixItems[i].TestCount <= 0) continue;

                if (mixItems[i].IsCharmItem && recipe.CharmOption == 'A')
                {
                    continue;
                }

                if (mixItems[i].IsChaosCharmItem && recipe.ChaosCharmOption == 'A')
                {
                    continue;
                }

                return false;
            }

            EvaluateMixItems(state, mixItems);
            return true;
        }

        private static void EvaluateMixItems(MixEvalState state, List<MixItem> mixItems)
        {
            state.FindLuck = false;
            state.TotalItemValue = 0;
            state.ExcellentItemValue = 0;
            state.EquipmentItemValue = 0;
            state.WingItemValue = 0;
            state.SetItemValue = 0;
            state.TotalNonJewelItemValue = 0;

            for (int i = 0; i < mixItems.Count; i++)
            {
                var it = mixItems[i];
                if (it.MixLuck) state.FindLuck = true;
                if ((it.SpecialItem & MixSpecialItem.Excellent) != 0) state.ExcellentItemValue += it.MixValue;
                if (it.IsEquipment) state.EquipmentItemValue += it.MixValue;
                if (it.IsWing) state.WingItemValue += it.MixValue;
                if ((it.SpecialItem & MixSpecialItem.SetItem) != 0) state.SetItemValue += it.MixValue;
                if (!it.IsJewelItem) state.TotalNonJewelItemValue += it.MixValue;
                state.TotalItemValue += it.MixValue;
            }
        }

        // Server-side rates of the +10 to +15 upgrades (mix id → base percent): +25 % with luck,
        // +5 % per additional Jewel of Chaos, capped at 100 %.
        private static readonly Dictionary<int, int> s_upgradeBaseRates = new()
        {
            [3] = 60, [4] = 60, [22] = 55, [23] = 55, [49] = 50, [50] = 50,
        };

        /// <summary>Success rate which each Jewel of Chaos beyond the first adds to a +10 to +15 upgrade, as configured on the server.</summary>
        private const int UpgradeRatePerAdditionalChaosJewel = 5;

        // Rate modifiers of the +10 to +15 upgrades per mixed item, as configured on the server
        // (SimpleCraftingSettings.SuccessPercentageAdditionFor*).
        private const int UpgradeRateForLuck = 25;
        private const int UpgradeRateForExcellentItem = -10;
        private const int UpgradeRateForAncientItem = -10;
        private const int UpgradeRateForGuardianItem = -10;
        private const int UpgradeRateForSocketItem = -20;

        private const short JewelOfChaosType = (12 * 512) + 15;
        private const short JewelOfCreationType = (14 * 512) + 22;

        /// <summary>Mix id of the fruit mix; the personal server mixes up to this many fruits at once.</summary>
        private const int FruitMixId = 6;
        private const int MaxFruitSets = 16;
        private const int FruitSuccessRate = 100;
        private const int MaxChaosJewelsForUpgrade = 10;

        private static int CalcMixRate(MixRecipe recipe, List<MixItem> mixItems, MixEvalState state)
        {
            if (recipe.MixId == FruitMixId)
            {
                // Server: the fruit mix always succeeds, for one fruit and for several at once.
                return FruitSuccessRate;
            }

            if (s_upgradeBaseRates.TryGetValue(recipe.MixId, out var upgradeRate))
            {
                int chaosJewels = mixItems.Where(i => i.Type == JewelOfChaosType).Sum(i => i.Count);
                upgradeRate += UpgradeRatePerAdditionalChaosJewel * Math.Max(0, chaosJewels - 1);

                // Talisman of Luck: +1 % per piece (server: AddPercentage 1, at most 10).
                upgradeRate += mixItems.Where(i => i.IsCharmItem).Sum(i => i.Count);

                // Per item, as the server's SimpleItemCraftingHandler does: luck +25 %, excellent, ancient and
                // "380" (guardian) items -10 % each, items with sockets -20 %.
                foreach (var item in mixItems)
                {
                    var details = item.SourceItem?.Details ?? default;
                    if (item.MixLuck) upgradeRate += UpgradeRateForLuck;
                    if (details.IsExcellent) upgradeRate += UpgradeRateForExcellentItem;
                    if (details.IsAncient) upgradeRate += UpgradeRateForAncientItem;
                    if ((item.SpecialItem & MixSpecialItem.Add380Item) != 0) upgradeRate += UpgradeRateForGuardianItem;
                    if (details.SocketCount > 0) upgradeRate += UpgradeRateForSocketItem;
                }

                return Math.Clamp(upgradeRate, 0, 100);
            }

            // Charm bonus (only type 'A' in original)
            int totalCharmBonus = 0;
            for (int i = 0; i < mixItems.Count; i++)
            {
                if (mixItems[i].IsCharmItem)
                {
                    totalCharmBonus += mixItems[i].Count;
                }
            }

            int iter = 0;
            float value = MixrateAddSub(recipe, state, ref iter);
            int successRate = (int)value;

            if (successRate > recipe.MaxSuccessRate)
            {
                successRate = recipe.MaxSuccessRate;
            }

            if (recipe.CharmOption == 'A')
            {
                successRate += totalCharmBonus;
            }

            if (successRate > 100)
            {
                successRate = 100;
            }

            if (successRate < 0)
            {
                successRate = 0;
            }

            return successRate;
        }

        private static float MixrateAddSub(MixRecipe recipe, MixEvalState state, ref int iter)
        {
            float left = 0;
            while (true)
            {
                if (iter >= recipe.NumRateData || recipe.RateTokens[iter].Op == MixRateOp.Rp)
                {
                    return left;
                }

                switch (recipe.RateTokens[iter].Op)
                {
                    case MixRateOp.Add:
                        iter++;
                        left += MixrateMulDiv(recipe, state, ref iter);
                        break;
                    case MixRateOp.Sub:
                        iter++;
                        left -= MixrateMulDiv(recipe, state, ref iter);
                        break;
                    default:
                        left = MixrateMulDiv(recipe, state, ref iter);
                        break;
                }
            }
        }

        private static float MixrateMulDiv(MixRecipe recipe, MixEvalState state, ref int iter)
        {
            float left = 0;
            while (true)
            {
                if (iter >= recipe.NumRateData || recipe.RateTokens[iter].Op == MixRateOp.Rp)
                {
                    return left;
                }

                switch (recipe.RateTokens[iter].Op)
                {
                    case MixRateOp.Add:
                    case MixRateOp.Sub:
                        return left;
                    case MixRateOp.Mul:
                        iter++;
                        left *= MixrateFactor(recipe, state, ref iter);
                        break;
                    case MixRateOp.Div:
                        iter++;
                        left /= MixrateFactor(recipe, state, ref iter);
                        break;
                    default:
                        left = MixrateFactor(recipe, state, ref iter);
                        break;
                }
            }
        }

        private static float MixrateFactor(MixRecipe recipe, MixEvalState state, ref int iter)
        {
            float value;
            var token = recipe.RateTokens[iter];
            switch (token.Op)
            {
                case MixRateOp.Lp:
                    iter++;
                    value = MixrateAddSub(recipe, state, ref iter);
                    break;
                case MixRateOp.Int:
                    iter++;
                    if (recipe.RateTokens[iter].Op != MixRateOp.Lp)
                    {
                        // Best effort: still evaluate.
                    }
                    iter++;
                    value = (int)MixrateAddSub(recipe, state, ref iter);
                    break;
                case MixRateOp.Number:
                    value = token.Value;
                    break;
                case MixRateOp.MaxRate:
                    value = recipe.MaxSuccessRate;
                    break;
                case MixRateOp.Item:
                    value = state.TotalItemValue;
                    break;
                case MixRateOp.Wing:
                    value = state.WingItemValue;
                    break;
                case MixRateOp.Excellent:
                    value = state.ExcellentItemValue;
                    break;
                case MixRateOp.Equip:
                    value = state.EquipmentItemValue;
                    break;
                case MixRateOp.Set:
                    value = state.SetItemValue;
                    break;
                case MixRateOp.LuckOpt:
                    value = state.FindLuck ? 25 : 0;
                    break;
                case MixRateOp.Level1:
                    value = state.FirstItemLevel;
                    break;
                case MixRateOp.NonJewelItem:
                    value = state.TotalNonJewelItemValue;
                    break;
                default:
                    value = 0;
                    break;
            }
            iter++;
            return value;
        }

        private static uint CalcRequiredZen(MixRecipe recipe, int successRate)
        {
            return recipe.RequiredZenType switch
            {
                'A' => recipe.RequiredZen,
                'C' => recipe.RequiredZen,
                'B' => (uint)(successRate * recipe.RequiredZen),
                _ => recipe.RequiredZen
            };
        }

        /// <summary>How loosely a recipe describes its ingredients: free item counts first, then type and level ranges.</summary>
        private static long RecipeSlack(MixRecipe recipe)
        {
            long counts = 0, ranges = 0;
            for (int i = 0; i < recipe.NumSources && i < recipe.Sources.Length; i++)
            {
                var s = recipe.Sources[i];
                counts += Math.Max(0, s.CountMax - s.CountMin);
                ranges += Math.Max(0, s.TypeMax - s.TypeMin) + Math.Max(0, s.LevelMax - s.LevelMin);
            }

            return counts * 1_000_000L + ranges;
        }

        private const int ChaosMixIdChaosWeapon = 1;
        private const int ChaosMixIdFirstWings = 11;

        /// <summary>Chaos Dragon Axe, Chaos Nature Bow and Chaos Lightning Staff.</summary>
        private static bool IsChaosWeapon(short type) => type is (2 * 512 + 6) or (4 * 512 + 6) or (5 * 512 + 7);

        private static bool IsBlessOrSoul(short type) => type is (14 * 512 + 13) or (14 * 512 + 14);

        /// <summary>
        /// A chaos weapon selects the mix by the jewels besides it, like the server: without Bless and Soul it's the
        /// first wings, with them a level upgrade. It's never the material of a new chaos weapon.
        /// </summary>
        private static int CountOf(List<MixItem> mixItems, short type) => mixItems.Where(i => i.Type == type).Sum(i => i.Count);

        /// <summary>The fruit mix needs a Jewel of Chaos for each Jewel of Creation (one fruit each).</summary>
        private static bool IsIncompleteFruitSet(MixRecipe recipe, List<MixItem> mixItems)
            => recipe.MixId == FruitMixId && CountOf(mixItems, JewelOfChaosType) < CountOf(mixItems, JewelOfCreationType);

        /// <summary>The mix which adds luck doesn't take an item which has luck already.</summary>
        private static bool IsLuckForLuckyItem(MixRecipe recipe, List<MixItem> mixItems)
            => recipe.MixId == PersonalMixIdAddLuck && mixItems.Any(m => m.MixLuck);

        private static bool IsExcludedByChaosWeapon(MixRecipe recipe, List<MixItem> mixItems)
        {
            if (!mixItems.Any(m => IsChaosWeapon(m.Type)))
            {
                return false;
            }

            return recipe.MixId == ChaosMixIdChaosWeapon
                   || (recipe.MixId == ChaosMixIdFirstWings && mixItems.Any(m => IsBlessOrSoul(m.Type)));
        }

        private static MixRecipe FindMostSimilarRecipe(IReadOnlyList<MixRecipe> recipes, List<MixItem> mixItems)
        {
            // The recipe which uses most of the items: an item which fits a source scores fully, one which only misses
            // the level less the further it is off; items the recipe doesn't use and sources nothing fits count against it.
            if (recipes == null || recipes.Count == 0)
            {
                return null;
            }

            MixRecipe best = null;
            int bestScore = int.MinValue;
            foreach (var recipe in recipes)
            {
                if (IsExcludedByChaosWeapon(recipe, mixItems))
                {
                    continue;
                }

                int sources = Math.Min(recipe.NumSources, recipe.Sources.Length);
                int score = 0;
                foreach (var item in mixItems)
                {
                    int itemScore = -30;
                    for (int j = 0; j < sources; j++)
                    {
                        var req = recipe.Sources[j];
                        if (CheckItem(req, item))
                        {
                            itemScore = 100;
                            break;
                        }

                        if (CheckItem(req with { LevelMin = 0, LevelMax = 255 }, item))
                        {
                            int distance = item.Level < req.LevelMin ? req.LevelMin - item.Level : item.Level - req.LevelMax;
                            itemScore = Math.Max(itemScore, 60 - Math.Min(50, distance * 5));
                        }
                    }

                    score += itemScore;
                }

                for (int j = 0; j < sources; j++)
                {
                    var req = recipe.Sources[j];
                    if (!IsOptionItem(req) && !mixItems.Any(m => CheckItem(req with { LevelMin = 0, LevelMax = 255 }, m)))
                    {
                        score -= 20;
                    }
                }

                if (score > bestScore)
                {
                    best = recipe;
                    bestScore = score;
                }
            }

            return best ?? recipes[0];
        }

        private static uint EvaluateMixItemValue(short type, InventoryItem item)
        {
            // Based on SourceMain5.2/source/MixMgr.cpp::EvaluateMixItemValue
            // Types are (Group * 512) + Id.
            // Jewel of Chaos: group 12 id 15 => 12*512+15 = 6159
            // Jewel of Bless: group 14 id 13 => 14*512+13 = 7181
            // Jewel of Soul:  group 14 id 14 => 14*512+14 = 7182
            // Jewel of Creation: group 14 id 22 => 14*512+22 = 7190
            // Jewel of Life: group 14 id 16 => 14*512+16 = 7184

            return type switch
            {
                6159 => 40000,
                7181 => 100000,
                7182 => 70000,
                7190 => 450000,
                7184 => 0,
                // Other items count with the buying price of this very item (level, options, luck), as the server does
                // (ItemPriceCalculator.CalculateFinalOldBuyingPrice); the static ItemValue of the definition is 0 for most items.
                _ => item == null ? 0u : (uint)Math.Max(0, ItemPriceCalculator.CalculateBuyPrice(item))
            };
        }
    }
}
