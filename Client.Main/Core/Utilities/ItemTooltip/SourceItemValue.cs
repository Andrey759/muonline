#pragma warning disable CS0162, CS0164
using System;
using static Client.Main.Core.Utilities.ItemTooltip.SourceConstants;

namespace Client.Main.Core.Utilities.ItemTooltip
{
    /// <summary>
    /// ItemValue (ZzzInfomation.cpp:1592-2340), CalcRepairCost (ZzzInventory.cpp:1205) and COMGEM::CalcItemValue (CComGem.cpp).
    /// goldType: 0 = buying price, 1 = selling price, 2 = repair base.
    /// </summary>
    public static class SourceItemValue
    {
        /// <summary>
        /// Personal server: a merchant pays half of the buying price (the original: a third), minus the same
        /// durability loss. Must match OpenMU <c>ItemPriceCalculator.MerchantSellingPriceDivisor</c>.
        /// </summary>
        private const long SellingPriceDivisor = 2;

        /// <summary>The base of the repair price is still a third of the buying price, as in the original.</summary>
        private const long RepairBaseDivisor = 3;

        // Personal server (06.12.2026): jewels cost a third of the original price, as the zen income was lowered
        // to a third. Must match OpenMU config."ItemPriceDefinition" (personal tmp/economy/30-jewel-shop-prices.sql).
        public const int JewelOfBlessPrice = 3_000_000;
        public const int JewelOfSoulPrice = 2_000_000;
        public const int JewelOfChaosPrice = 250_000;
        public const int JewelOfLifePrice = 15_000_000;
        public const int JewelOfCreationPrice = 12_000_000;

        // Personal server (06.12.2026): NPC shop prices (everything except equipment and jewels) cost a third of the
        // original, as the zen income was lowered to a third. Must match OpenMU config."ItemPriceDefinition" /
        // config."ItemDefinition"."Value" (personal tmp/economy/32-shop-prices.sql). Third(x) is the server's
        // RoundPrice(x / 3).
        private static long Third(long original)
        {
            long price = original / 3;
            return price >= 1000 ? price / 100 * 100 : price >= 100 ? price / 10 * 10 : price;
        }

        private static long ShopPetPrice(long buyingPrice, int goldType)
            => goldType == 0 ? buyingPrice : buyingPrice / (goldType == 1 ? SellingPriceDivisor : RepairBaseDivisor);

        /// <summary>
        /// Skill orbs, scrolls and parchments (OpenMU price "Fixed value" = ItemDefinition.Value) and their price,
        /// by item type (group * 512 + number). Replaces the Money of Item.bmd, which differs from the server's value
        /// for the Dark Lord parchments.
        /// </summary>
        private static readonly System.Collections.Generic.Dictionary<int, long> PersonalFixedPrices = new()
        {
        [12 * 512 + 7] = 9600, // Orb of Twisting Slash
        [12 * 512 + 8] = 260, // Orb of Healing
        [12 * 512 + 9] = 1000, // Orb of Greater Defense
        [12 * 512 + 10] = 2300, // Orb of Greater Damage
        [12 * 512 + 11] = 50, // Orb of Summoning
        [12 * 512 + 12] = 50000, // Orb of Rageful Blow
        [12 * 512 + 13] = 3300, // Orb of Impale
        [12 * 512 + 14] = 14300, // Orb of Greater Fortitude
        [12 * 512 + 16] = 17000, // Orb of Fire Slash
        [12 * 512 + 17] = 24000, // Orb of Penetration
        [12 * 512 + 18] = 65000, // Orb of Ice Arrow
        [12 * 512 + 19] = 28300, // Orb of Death Stab
        [12 * 512 + 21] = 38300, // Scroll of FireBurst
        [12 * 512 + 22] = 125000, // Scroll of Summon
        [12 * 512 + 23] = 73300, // Scroll of Critical Damage
        [12 * 512 + 24] = 98300, // Scroll of Electric Spark
        [12 * 512 + 35] = 100000, // Scroll of Fire Scream
        [12 * 512 + 44] = 126600, // Crystal of Destruction
        [12 * 512 + 45] = 126600, // Crystal of Multi-Shot
        [12 * 512 + 46] = 83300, // Crystal of Recovery
        [12 * 512 + 47] = 126600, // Crystal of Flame Strike
        [12 * 512 + 48] = 126600, // Scroll of Chaotic Diseier
        [15 * 512 + 0] = 5600, // Scroll of Poison
        [15 * 512 + 1] = 3600, // Scroll of Meteorite
        [15 * 512 + 2] = 1000, // Scroll of Lighting
        [15 * 512 + 3] = 100, // Scroll of Fire Ball
        [15 * 512 + 4] = 7000, // Scroll of Flame
        [15 * 512 + 5] = 1600, // Scroll of Teleport
        [15 * 512 + 6] = 4600, // Scroll of Ice
        [15 * 512 + 7] = 8300, // Scroll of Twister
        [15 * 512 + 8] = 11600, // Scroll of Evil Spirit
        [15 * 512 + 9] = 20000, // Scroll of Hellfire
        [15 * 512 + 10] = 360, // Scroll of Power Wave
        [15 * 512 + 11] = 33300, // Scroll of Aqua Beam
        [15 * 512 + 12] = 58300, // Scroll of Cometfall
        [15 * 512 + 13] = 88300, // Scroll of Inferno
        [15 * 512 + 14] = 81600, // Scroll of Teleport Ally
        [15 * 512 + 15] = 45000, // Scroll of Soul Barrier
        [15 * 512 + 16] = 115000, // Scroll of Decay
        [15 * 512 + 17] = 105000, // Scroll of Ice Storm
        [15 * 512 + 18] = 136600, // Scroll of Nova
        [15 * 512 + 19] = 58300, // Chain Lightning Parchment
        [15 * 512 + 20] = 33300, // Drain Life Parchment
        [15 * 512 + 21] = 105000, // Lightning Shock Parchment
        [15 * 512 + 22] = 81600, // Damage Reflection Parchment
        [15 * 512 + 23] = 88300, // Berserker Parchment
        [15 * 512 + 24] = 45000, // Sleep Parchment
        [15 * 512 + 26] = 136600, // Weakness Parchment
        [15 * 512 + 27] = 150000, // Innovation Parchment
        [15 * 512 + 28] = 141600, // Scroll of Wizardry Enhance
        [15 * 512 + 29] = 126600, // Scroll of Gigantic Storm
        [15 * 512 + 30] = 58300, // Chain Drive Parchment
        [15 * 512 + 31] = 115000, // Dark Side Parchment
        [15 * 512 + 32] = 88300, // Dragon Roar Parchment
        [15 * 512 + 33] = 115000, // Dragon Slasher Parchment
        [15 * 512 + 34] = 115000, // Ignore Defense Parchment
        [15 * 512 + 35] = 88300, // Increase Health Parchment
        [15 * 512 + 36] = 20000, // Increase Block Parchment
        };

        /// <summary>Dark Horse / Dark Raven pet level from the pet info packet (-1 = unknown, PET_TYPE_NONE).</summary>
        public static long ItemValue(SourceItem ip, int goldType, int petLevel = -1)
    {
    if (ip.Type == -1) return 0;

    SourceItemAttribute p = ip.Attribute;

    long Gold = 0;

    if (p.iZen != 0 || PersonalFixedPrices.ContainsKey(ip.Type))
    {
        Gold = PersonalFixedPrices.TryGetValue(ip.Type, out var personalPrice) ? personalPrice : p.iZen;

        if (goldType != 0)
        {
            Gold = Gold / (goldType == 1 ? SellingPriceDivisor : RepairBaseDivisor);
        }

        if (Gold >= 1000)
            Gold = Gold / 100 * 100;
        else if (Gold >= 100)
            Gold = Gold / 10 * 10;

        return (int)Gold;
    }

    int Type = ip.Type / MAX_ITEM_INDEX;
    int Level = ip.Level;
    bool Excellent = false;
    for (int i = 0; i < ip.SpecialNum; i++)
    {
        switch (ip.Special[i])
        {
        case AT_IMPROVE_LIFE:
        case AT_IMPROVE_MANA:
        case AT_DECREASE_DAMAGE:
        case AT_REFLECTION_DAMAGE:
        case AT_IMPROVE_BLOCKING_PERCENT:
        case AT_IMPROVE_GAIN_GOLD:
        case AT_EXCELLENT_DAMAGE:
        case AT_IMPROVE_DAMAGE_LEVEL:
        case AT_IMPROVE_DAMAGE_PERCENT:
        case AT_IMPROVE_MAGIC_LEVEL:
        case AT_IMPROVE_MAGIC_PERCENT:
        case AT_IMPROVE_ATTACK_SPEED:
        case AT_IMPROVE_GAIN_LIFE:
        case AT_IMPROVE_GAIN_MANA:
            Excellent = true;
            break;
        }
    }
    int Level2 = p.Level + Level * 3;
    if (Excellent)
        Level2 += 25;

    if (ip.Type == ITEM_BOLT)
    {
        int sellMoney = 0;

        switch (Level)
        {
        case    0:
            sellMoney = (int)Third(100);
            break;
        case    1:
            sellMoney = (int)Third(1400);
            break;
        case    2:
            sellMoney = (int)Third(2200);
            break;
        case    3:
            sellMoney = (int)Third(3000);
            break;
        }
        if (p.Durability > 0)
            Gold = (sellMoney * ip.Durability / p.Durability);//+(170*(Level*2));
    }
    else if (ip.Type == ITEM_ARROWS)
    {
        int sellMoney = 0;

        switch (Level)
        {
        case    0:
            sellMoney = (int)Third(70);
            break;
        case    1:
            sellMoney = (int)Third(1200);
            break;
        case    2:
            sellMoney = (int)Third(2000);
            break;
        case    3:
            sellMoney = (int)Third(2800);
            break;
        }
        if (p.Durability > 0)
            Gold = (sellMoney * ip.Durability / p.Durability);//+(80*(Level*2));
    }
    else if (COMGEM.isCompiledGem(ip))
    {
        Gold = CalcCompiledGemValue(ip);
    }
    else if (ip.Type == ITEM_JEWEL_OF_BLESS)
    {
        Gold = JewelOfBlessPrice;
    }
    else if (ip.Type == ITEM_JEWEL_OF_SOUL)
    {
        Gold = JewelOfSoulPrice;
    }
    else if (ip.Type == ITEM_JEWEL_OF_CHAOS)
    {
        Gold = JewelOfChaosPrice;
    }
    else if (ip.Type == ITEM_JEWEL_OF_LIFE)
    {
        Gold = JewelOfLifePrice;
    }
    else if (ip.Type == ITEM_JEWEL_OF_CREATION)
    {
        Gold = JewelOfCreationPrice;
    }
    else if (ip.Type == ITEM_POTION + 141)
    {
        Gold = 224000 * 3;
    }
    else if (ip.Type == ITEM_POTION + 142)
    {
        Gold = 182000 * 3;
    }
    else if (ip.Type == ITEM_POTION + 143)
    {
        Gold = 157000 * 3;
    }
    else if (ip.Type == ITEM_POTION + 144)
    {
        Gold = 121000 * 3;
    }

    else if (ip.Type == ITEM_LOCHS_FEATHER)
    {
        switch (Level)
        {
        case 0: Gold = 180000;  break;
        case 1: Gold = 7500000; break;
        }
    }
    else if (ip.Type == ITEM_HORN_OF_DINORANT)
    {
        Gold = 960000;
        for (int i = 0; i < ip.SpecialNum; i++)
        {
            switch (ip.Special[i])
            {
            case AT_DAMAGE_ABSORB:
            case AT_IMPROVE_AG_MAX:
            case AT_IMPROVE_ATTACK_SPEED:
                Gold += 300000;
                break;
            }
        }
    }
    else if (ip.Type == ITEM_FRUITS)
    {
        Gold = 33000000;
    }
    else if (ip.Type == ITEM_SCROLL_OF_ARCHANGEL || ip.Type == ITEM_BLOOD_BONE)
    {
        switch (Level)
        {
        case 1: Gold = Third(10000); break;
        case 2: Gold = Third(50000); break;
        case 3: Gold = Third(100000); break;
        case 4: Gold = Third(300000); break;
        case 5: Gold = Third(500000); break;
        case 6: Gold = Third(800000); break;
        case 7: Gold = Third(1000000); break;
        case 8: Gold = Third(1200000); break;
        default:
            Gold = 0;
            break;
        }
    }
    else if (ip.Type == ITEM_INVISIBILITY_CLOAK)
    {
        Gold = (long)(200000 + 20000 * (Level - 1));
        if (Level == 1)
        {
            Gold = 50000;
        }
        Gold *= 3;
    }
    else if (ip.Type == ITEM_LOST_MAP)
    {
        Gold = 200000 * 3;
    }
    else if (ip.Type == ITEM_SYMBOL_OF_KUNDUN)
    {
        Gold = (long)(ip.Durability * 10000) * 3;
    }
    else if (ip.Type == ITEM_POTION + 111)
    {
        Gold = 200000 * 3;
    }
    else if (ip.Type == ITEM_POTION + 110)
    {
        Gold = (long)(ip.Durability * 10000) * 3;
    }
    else if (ITEM_GAIONS_ORDER == ip.Type)
    {
        Gold = 10000 * 3;
    }
    else if (ITEM_COMPLETE_SECROMICON == ip.Type)
    {
        Gold = 10000 * 3;
    }
    else if (ITEM_SUSPICIOUS_SCRAP_OF_PAPER == ip.Type || ITEM_FIRST_SECROMICON_FRAGMENT <= ip.Type && ip.Type <= ITEM_SIXTH_SECROMICON_FRAGMENT)
    {
        Gold = (long)((long)ip.Durability * 10000) * 3;
    }
    else if (ip.Type == ITEM_ARMOR_OF_GUARDSMAN)
    {
        Gold = Third(5000);
    }
    else if (ip.Type == ITEM_POTION + 21)
    {
        if (Level == 0)
            Gold = 9000;
        else if (Level == 1)
            Gold = 9000;
        else if (Level == 2)
            Gold = 3000 * 3;
        else if (Level == 3)
        {
            Gold = (long)ip.Durability * 3900;
        }
    }
    else if (ip.Type == ITEM_DEVILS_EYE)
    {
        int[] iValue = { 30000, 10000, 50000, 100000, 300000, 500000, 800000, 1000000 };
        Gold = Third(iValue[Math.Min(Math.Max(0, Level), 7)]);
    }
    else if (ip.Type == ITEM_DEVILS_KEY)
    {
        int[] iValue = { 30000, 15000, 75000, 150000, 450000, 750000, 1200000, 1500000 };
        Gold = Third(iValue[Math.Min(Math.Max(0, Level), 7)]);
    }
    else if (ip.Type == ITEM_DEVILS_INVITATION)
    {
        // +7 was 180000 here, but the server charged (level - 1) * 60000 = 360000: aligned to the server.
        int[] iValue = { 120000, 60000, 84000, 120000, 180000, 240000, 300000, 360000 };
        Gold = Third(iValue[Math.Min(Math.Max(0, Level), 7)]);
    }
    else if (ip.Type == ITEM_OLD_SCROLL || ip.Type == ITEM_ILLUSION_SORCERER_COVENANT || ip.Type == ITEM_SCROLL_OF_BLOOD)
    {
        switch (Level)
        {
        case 1: Gold = Third(500000); break;
        case 2: Gold = Third(600000); break;
        case 3: Gold = Third(800000); break;
        case 4: Gold = Third(1000000); break;
        case 5: Gold = Third(1200000); break;
        case 6: Gold = Third(1400000); break;
        default:
            Gold = Third(3000 * 3);
            break;
        }
    }
    else if (ip.Type == ITEM_SCROLL_OF_EMPEROR_RING_OF_HONOR || ip.Type == ITEM_BROKEN_SWORD_DARK_STONE || ip.Type == ITEM_TEAR_OF_ELF || ip.Type == ITEM_SOUL_SHARD_OF_WIZARD
        || ip.Type == ITEM_FLAME_OF_DEATH_BEAM_KNIGHT || ip.Type == ITEM_HORN_OF_HELL_MAINE || ip.Type == ITEM_FEATHER_OF_DARK_PHOENIX || ip.Type == ITEM_EYE_OF_ABYSSAL
        )
    {
        Gold = 9000;
    }
    else if (ip.Type == ITEM_ALE && Level == 1)
    {
        Gold = 1000;
    }
    else if (ip.Type == ITEM_ALE)
    {
        // Personal server: cheap Ale in the potion stores, OpenMU price definition "Ale" = 100, a third since 06.12.2026
        // (projects/personal/mu-online/tmp/economy/13-shops-alcohol.sql, 32-shop-prices.sql).
        Gold = Third(100);
    }
    else if (ip.Type == ITEM_POTION + 20)
    {
        Gold = 900;
    }
    else if (ip.Type == ITEM_CHRISTMAS_STAR)
    {
        Gold = 200000;
    }
    else if (ip.Type == ITEM_FIRECRACKER)
    {
        Gold = 200000;
    }
    else if (ip.Type == ITEM_GM_GIFT)
    {
        Gold = 33 * 3;
    }
    else if (ip.Type == ITEM_TOWN_PORTAL_SCROLL)
    {
        Gold = Third(750);
    }
    else if (ip.Type == ITEM_JEWEL_OF_GUARDIAN)
    {
        Gold = 60000000;
    }
    else if (ip.Type == ITEM_SIEGE_POTION)
    {
        switch (Level)
        {
        case 0: Gold = (long)900000 * ip.Durability; break;
        case 1: Gold = (long)450000 * ip.Durability; break;
        }
    }
    else if (ip.Type == ITEM_HELPER + 7)
    {
        switch (Level)
        {
        case 0: Gold = 1500000; break;
        case 1: Gold = 1200000; break;
        }
    }
    else if (ip.Type == ITEM_LIFE_STONE_ITEM)
    {
        switch (Level)
        {
        case 0: Gold = 100000; break;
        case 1: Gold = 2400000; break;
        }
    }
    else if (ip.Type >= ITEM_SMALL_SHIELD_POTION && ip.Type <= ITEM_LARGE_SHIELD_POTION)
    {
        switch (ip.Type)
        {
        case ITEM_SMALL_SHIELD_POTION:
            Gold = 2000;
            break;
        case ITEM_MEDIUM_SHIELD_POTION:
            Gold = 4000;
            break;
        case ITEM_LARGE_SHIELD_POTION:
            Gold = 6000;
            break;
        }
        Gold *= ip.Durability;
    }
    else if (ip.Type >= ITEM_SMALL_COMPLEX_POTION && ip.Type <= ITEM_LARGE_COMPLEX_POTION)
    {
        switch (ip.Type)
        {
        case ITEM_SMALL_COMPLEX_POTION:
            Gold = 2500;
            break;
        case ITEM_MEDIUM_COMPLEX_POTION:
            Gold = 5000;
            break;
        case ITEM_LARGE_COMPLEX_POTION:
            Gold = 7500;
            break;
        }
        Gold *= ip.Durability;
    }
    else if (ip.Type == ITEM_POTION + 100)
    {
        Gold = 100 * 3;
        Gold *= ip.Durability;
    }
    else if (ip.Type == ITEM_GOLDEN_CHERRY_BLOSSOM_BRANCH || ip.Type == ITEM_CHERRY_BLOSSOM_WINE || ip.Type == ITEM_CHERRY_BLOSSOM_RICE_CAKE || ip.Type == ITEM_CHERRY_BLOSSOM_FLOWER_PETAL)
    {
        Gold = 300;
        Gold *= ip.Durability;
    }

    else if (p.Value > 0)
    {
        Gold = p.Value * p.Value * 10 / 12;

        if (ip.Type == ITEM_LARGE_HEALING_POTION || ip.Type == ITEM_LARGE_MANA_POTION)
        {
            Gold = 1500;
        }

        if (ip.Type >= ITEM_POTION && ip.Type <= ITEM_ANTIDOTE)
        {
            // Personal server: cheap potions sold in stacks of 255, one potion costs a third (06.12.2026). Must match
            // the OpenMU price definitions "Personal potions" / "Personal large potions"
            // (projects/personal/mu-online/tmp/economy/06-shops.sql, 32-shop-prices.sql).
            Gold = ip.Type == ITEM_LARGE_HEALING_POTION || ip.Type == ITEM_LARGE_MANA_POTION
                ? (40 + 16 * Level / 3) / 3
                : p.Value * (long)Math.Pow(2, Level) / 3;
            Gold *= (long)ip.Durability;
            Gold = Gold >= 1000 ? Gold / 100 * 100 : Gold >= 100 ? Gold / 10 * 10 : Gold; // server RoundPrice

            if (goldType != 0)
            {
                Gold = Gold / (goldType == 1 ? SellingPriceDivisor : RepairBaseDivisor);
                Gold = Gold / 10 * 10;
            }
            return (long)Gold;
        }
    }
    else if (ip.Type == ITEM_WIZARDS_RING)
    {
        if (Level == 0)
            Gold = 3000;
        else if (Level == 1)
            Gold = 0;
    }
    else if (ip.Type == ITEM_FLAME_OF_CONDOR || ip.Type == ITEM_FEATHER_OF_CONDOR)
    {
        Gold = 3000000;
    }
    else if (ip.Type == ITEM_SPIRIT)
    {
        switch (Level)
        {
        case 0: Gold = 10000000 * 3; break;
        case 1: Gold = 5000000 * 3;  break;
        }
    }
    else if (((Type == 12 && (ip.Type > ITEM_WINGS_OF_DARKNESS
        && !(ip.Type >= ITEM_WING_OF_STORM && ip.Type <= ITEM_WING_OF_DIMENSION)
        && (ip.Type != ITEM_CAPE_OF_OVERRULE)
        )) || Type == 13 || Type == 15))
    {
        Gold = (long)100 + Level2 * Level2 * Level2;

        for (int i = 0; i < ip.SpecialNum; i++)
        {
            switch (ip.Special[i])
            {
            case AT_LIFE_REGENERATION:
                Gold += Gold * ip.SpecialValue[i];
                break;
            }
        }
    }
    else if (ip.Type == ITEM_POTION + 53)
    {
        Gold = 0;
    }
    else
    {
        switch (Level)
        {
        case 5:Level2 += 4; break;
        case 6:Level2 += 10; break;
        case 7:Level2 += 25; break;
        case 8:Level2 += 45; break;
        case 9:Level2 += 65; break;
        case 10:Level2 += 95; break;
        case 11:Level2 += 135; break;
        case 12:Level2 += 185; break;
        case 13:Level2 += 245; break;
        case 14:Level2 += 305; break;
        case 15:Level2 += 365; break;
        }
        if ((Type == 12 && ip.Type <= ITEM_WINGS_OF_DARKNESS) || ip.Type == ITEM_CAPE_OF_LORD || (ip.Type >= ITEM_WING_OF_STORM && ip.Type <= ITEM_WING_OF_DIMENSION)
            || (ip.Type == ITEM_CAPE_OF_OVERRULE))
        {
            Gold = (long)(40000000 + ((40 + Level2) * Level2 * Level2 * 11));
        }
        else
        {
            Gold = (long)100 + (40 + Level2) * Level2 * Level2 / 8;
        }
        if (Type >= 0 && Type <= 6)
        {
            if (!p.TwoHand)
                Gold = Gold * 80 / 100;
        }
        for (int i = 0; i < ip.SpecialNum; i++)
        {
            switch (ip.Special[i])
            {
            case AT_SKILL_BLOCKING:
            case AT_SKILL_SWORD1:
            case AT_SKILL_SWORD2:
            case AT_SKILL_SWORD3:
            case AT_SKILL_SWORD4:
            case AT_SKILL_SWORD5:
            case AT_SKILL_MANY_ARROW_UP:
            case AT_SKILL_MANY_ARROW_UP + 1:
            case AT_SKILL_MANY_ARROW_UP + 2:
            case AT_SKILL_MANY_ARROW_UP + 3:
            case AT_SKILL_MANY_ARROW_UP + 4:
            case AT_SKILL_CROSSBOW:
            case AT_SKILL_RECOVER:
            case AT_SKILL_GAOTIC:
            case AT_SKILL_MULTI_SHOT:
            case AT_SKILL_POWER_SLASH_UP:
            case AT_SKILL_POWER_SLASH_UP + 1:
            case AT_SKILL_POWER_SLASH_UP + 2:
            case AT_SKILL_POWER_SLASH_UP + 3:
            case AT_SKILL_POWER_SLASH_UP + 4:
            case AT_SKILL_ICE_BLADE:
            case AT_SKILL_THRUST:
            case AT_SKILL_STAMP:
                Gold += (long)((double)Gold * 1.5f);
                break;
            case AT_IMPROVE_DAMAGE:
            case AT_IMPROVE_MAGIC:
            case AT_IMPROVE_CURSE:
            case AT_IMPROVE_DEFENSE:
            case AT_LIFE_REGENERATION:
                if ((Type == 12 && ip.Type <= ITEM_WINGS_OF_DARKNESS)

                    || (ip.Type >= ITEM_WING_OF_STORM && ip.Type <= ITEM_WING_OF_DIMENSION)
                    || (ip.Type >= ITEM_CAPE_OF_FIGHTER && ip.Type <= ITEM_CAPE_OF_OVERRULE)
                    )    //  날개.
                {
                    int iOption = ip.SpecialValue[i];
                    if (AT_LIFE_REGENERATION == ip.Special[i])
                    {
                        iOption *= 4;
                    }
                    switch (iOption)
                    {
                    case 4:Gold += (long)((double)Gold * 6 / 10); break;
                    case 8:Gold += (long)((double)Gold * 14 / 10); break;
                    case 12:Gold += (long)((double)Gold * 28 / 10); break;
                    case 16:Gold += (long)((double)Gold * 56 / 10); break;
                    }
                }
                else
                {
                    switch (ip.SpecialValue[i])
                    {
                    case 4:Gold += (long)((double)Gold * 6 / 10); break;
                    case 8:Gold += (long)((double)Gold * 14 / 10); break;
                    case 12:Gold += (long)((double)Gold * 28 / 10); break;
                    case 16:Gold += (long)((double)Gold * 56 / 10); break;
                    }
                }
                break;
            case AT_IMPROVE_BLOCKING:
                switch (ip.SpecialValue[i])
                {
                case 5:Gold += (long)((double)Gold * 6 / 10); break;
                case 10:Gold += (long)((double)Gold * 14 / 10); break;
                case 15:Gold += (long)((double)Gold * 28 / 10); break;
                case 20:Gold += (long)((double)Gold * 56 / 10); break;
                }
                break;
            case AT_LUCK:
                Gold += (long)((double)Gold * 25 / 100);
                break;
            case AT_IMPROVE_LIFE:
            case AT_IMPROVE_MANA:
            case AT_DECREASE_DAMAGE:
            case AT_REFLECTION_DAMAGE:
            case AT_IMPROVE_BLOCKING_PERCENT:
            case AT_IMPROVE_GAIN_GOLD:
            case AT_EXCELLENT_DAMAGE:
            case AT_IMPROVE_DAMAGE_LEVEL:
            case AT_IMPROVE_DAMAGE_PERCENT:
            case AT_IMPROVE_MAGIC_LEVEL:
            case AT_IMPROVE_MAGIC_PERCENT:
            case AT_IMPROVE_GAIN_LIFE:
            case AT_IMPROVE_GAIN_MANA:
            case AT_IMPROVE_ATTACK_SPEED:
                Gold += Gold;
                break;
            case AT_IMPROVE_EVADE:
                Gold += Gold;
                break;
            case AT_IMPROVE_HP_MAX:
            case AT_IMPROVE_MP_MAX:
            case AT_ONE_PERCENT_DAMAGE:
            case AT_IMPROVE_AG_MAX:
            case AT_DAMAGE_ABSORB:
            case AT_DAMAGE_REFLECTION:
            case AT_RECOVER_FULL_LIFE:
            case AT_RECOVER_FULL_MANA:
                Gold += (long)((double)Gold * 25 / 100);
                break;
            }
        }
        Gold += SourceSocketItems.CalcSocketBonusItemValue(ip, Gold);
    }
    Gold = Math.Min(Gold, 3000000000L);

    if (goldType == 2)
    {
        if (Gold >= 1000)
        {
            Gold = (Gold / 100) * 100;
        }
        else if (Gold >= 100)
        {
            Gold = (Gold / 10) * 10;
        }
    }

    if (goldType != 0)
    {
        Gold = Gold / (goldType == 1 ? SellingPriceDivisor : RepairBaseDivisor);
    }

    if (ip.Type == ITEM_SPLINTER_OF_ARMOR)
        Gold = (long)ip.Durability * 50;
    else if (ip.Type == ITEM_BLESS_OF_GUARDIAN)
        Gold = (long)ip.Durability * 100;
    else if (ip.Type == ITEM_CLAW_OF_BEAST)
        Gold = (long)ip.Durability * 1000;
    else if (ip.Type == ITEM_FRAGMENT_OF_HORN)
        Gold = (long)ip.Durability * 10000;
    else if (ip.Type == ITEM_BROKEN_HORN)
        Gold = 30000;
    else if (ip.Type == ITEM_HORN_OF_FENRIR)
        Gold = 50000;

    if (ip.Type >= ITEM_PUMPKIN_OF_LUCK && ip.Type <= ITEM_JACK_OLANTERN_DRINK)
    {
        Gold = (long)ip.Durability * 50;
    }

    if (ip.Type == ITEM_HELPER + 71 || ip.Type == ITEM_HELPER + 72 || ip.Type == ITEM_HELPER + 73 || ip.Type == ITEM_HELPER + 74 || ip.Type == ITEM_HELPER + 75)
    {
        Gold = 2000000;
    }

    if ((ip.Type == ITEM_DARK_HORSE_ITEM) || (ip.Type == ITEM_DARK_RAVEN_ITEM))
    {
        if (petLevel < 0) return -1; // giPetManager::GetPetInfo: PET_TYPE_NONE




        Gold = ip.Type == ITEM_DARK_HORSE_ITEM ? petLevel * 2000000L : petLevel * 1000000L; // giPetManager::GetPetItemValue
    }

    switch (ip.Type)
    {
    case ITEM_POTION + 112:
    case ITEM_POTION + 113:
    case ITEM_POTION + 121:
    case ITEM_POTION + 122:
    case ITEM_POTION + 123:
    case ITEM_POTION + 124:
    case ITEM_PET_PANDA:
    case ITEM_PANDA_TRANSFORMATION_RING:
    case ITEM_HELPER + 109:
    case ITEM_HELPER + 110:
    case ITEM_HELPER + 111:
    case ITEM_HELPER + 112:
    case ITEM_HELPER + 113:
    case ITEM_HELPER + 114:
    case ITEM_HELPER + 115:
        Gold = 1000;
        break;
    // Personal server (06.12.2026): the shop pets cost more than the symbolic 1000. Must match the "Value" of the
    // OpenMU item definitions (personal tmp/economy/32-shop-prices.sql).
    // This switch comes after the division for the selling price / repair base, so it is done here.
    case ITEM_HELPER + 0: // Guardian Angel
        Gold = ShopPetPrice(4000, goldType);
        break;
    case ITEM_HELPER + 1: // Imp
        Gold = ShopPetPrice(7300, goldType);
        break;
    case ITEM_HELPER + 2: // Horn of Uniria
        Gold = ShopPetPrice(5200, goldType);
        break;
    case ITEM_DEMON:
    case ITEM_SPIRIT_OF_GUARDIAN:
        Gold = ShopPetPrice(60000, goldType);
        break;
    case ITEM_SKELETON_TRANSFORMATION_RING:
    case ITEM_PET_SKELETON:
        Gold = 2000;
        break;
    case ITEM_WING + 130:
    case ITEM_WING + 131:
    case ITEM_WING + 132:
    case ITEM_WING + 133:
    case ITEM_WING + 134:
    case ITEM_WING + 135:
        Gold = 80;
        break;
    }

    if (ip.Type == ITEM_TRANSFORMATION_RING || ip.Type == ITEM_WIZARDS_RING || ip.Type == ITEM_ARMOR_OF_GUARDSMAN)
        goto EXIT_CALCULATE;
    if (ip.Type == ITEM_BOLT || ip.Type == ITEM_ARROWS || ip.Type >= ITEM_POTION)
        goto EXIT_CALCULATE;
    if (ip.Type >= ITEM_ORB_OF_TWISTING_SLASH && ip.Type <= ITEM_ORB_OF_DEATH_STAB)
        goto EXIT_CALCULATE;
    if ((ip.Type >= ITEM_LOCHS_FEATHER && ip.Type <= ITEM_WEAPON_OF_ARCHANGEL) || ip.Type == ITEM_POTION + 21)
        goto EXIT_CALCULATE;
    if (ip.Type == ITEM_SIEGE_POTION || ip.Type == ITEM_HELPER + 7 || ip.Type == ITEM_LIFE_STONE_ITEM)
        goto EXIT_CALCULATE;
    if ((ip.Type >= ITEM_OLD_SCROLL) && (ip.Type <= ITEM_SCROLL_OF_BLOOD))
        goto EXIT_CALCULATE;

    switch (ip.Type)
    {
    case ITEM_POTION + 112:	goto EXIT_CALCULATE;
        // MODEL_POTION+113
    case ITEM_POTION + 113:	goto EXIT_CALCULATE;
    case ITEM_POTION + 121:	goto EXIT_CALCULATE;
    case ITEM_POTION + 122:	goto EXIT_CALCULATE;
    case ITEM_POTION + 123:	goto EXIT_CALCULATE;
    case ITEM_POTION + 124:	goto EXIT_CALCULATE;
    case ITEM_WING + 130:
    case ITEM_WING + 131:
    case ITEM_WING + 132:
    case ITEM_WING + 133:
    case ITEM_WING + 134:
    case ITEM_WING + 135:
        goto EXIT_CALCULATE;
    case ITEM_SKELETON_TRANSFORMATION_RING:
        goto EXIT_CALCULATE;
    case ITEM_PET_SKELETON:
        goto EXIT_CALCULATE;
    case ITEM_PET_PANDA:
        goto EXIT_CALCULATE;
    case ITEM_PANDA_TRANSFORMATION_RING:
        goto EXIT_CALCULATE;
    case ITEM_DEMON:
    case ITEM_SPIRIT_OF_GUARDIAN:
    case ITEM_HELPER + 0:
    case ITEM_HELPER + 1:
    case ITEM_HELPER + 2:
        goto EXIT_CALCULATE;
    case ITEM_HELPER + 109:
        goto EXIT_CALCULATE;
    case ITEM_HELPER + 110:
        goto EXIT_CALCULATE;
    case ITEM_HELPER + 111:
        goto EXIT_CALCULATE;
    case ITEM_HELPER + 112:
        goto EXIT_CALCULATE;
    case ITEM_HELPER + 113:
        goto EXIT_CALCULATE;
    case ITEM_HELPER + 114:
        goto EXIT_CALCULATE;
    case ITEM_HELPER + 115:
        goto EXIT_CALCULATE;
    case ITEM_HELPER + 128:
    case ITEM_HELPER + 129:
    case ITEM_HELPER + 134:
        goto EXIT_CALCULATE;
    case ITEM_HELPER + 130:
    case ITEM_HELPER + 131:
    case ITEM_HELPER + 132:
    case ITEM_HELPER + 133:
        goto EXIT_CALCULATE;
    }

    if (goldType == 1 && !(ip.Type >= ITEM_SPLINTER_OF_ARMOR && ip.Type <= ITEM_HORN_OF_FENRIR))
    {
        //        wchar_t Text[100];
                //int repairGold = ConvertRepairGold(Gold,ip.Durability, p.Durability, ip.Type, Text);
        long maxDurability = SourceItemAttributes.CalcMaxDurability(ip, p, Level);
        float persent = 1f - ((float)ip.Durability / (float)maxDurability);
        var repairGold = (long)(Gold * 0.6f * persent);

        if (ip.Type == ITEM_SPIRIT)
            repairGold = 0;

        Gold -= repairGold;
    }
EXIT_CALCULATE:

    if (Gold >= 1000)
    {
        Gold = (Gold / 100) * 100;
    }
    else if (Gold >= 100)
    {
        Gold = (Gold / 10) * 10;
    }
    if (SourceItemAttributes.Check_LuckyItem(ip.Type))	Gold = 0;

    return (long)Gold;
        }

        // COMGEM::CalcItemValue (CComGem.cpp)
        public static int CalcCompiledGemValue(SourceItem p)
        {
            int Level = p.Level;
            switch (COMGEM.CheckOneItem(p))
            {
                case COMGEM.eBLESS_C: return JewelOfBlessPrice * (Level + 1) * COMGEM.FIRST;
                case COMGEM.eSOUL_C: return JewelOfSoulPrice * (Level + 1) * COMGEM.FIRST;
                case COMGEM.eLIFE_C: return JewelOfLifePrice * (Level + 1) * COMGEM.FIRST;
                case COMGEM.eCREATE_C: return JewelOfCreationPrice * (Level + 1) * COMGEM.FIRST;
                case COMGEM.ePROTECT_C: return 60000000 * (Level + 1) * COMGEM.FIRST;
                case COMGEM.eCHAOS_C: return JewelOfChaosPrice * (Level + 1) * COMGEM.FIRST;
                case COMGEM.eGEMSTONE_C:
                case COMGEM.eHARMONY_C:
                case COMGEM.eLOW_C:
                case COMGEM.eUPPER_C:
                    return 18600 * (Level + 1) * COMGEM.FIRST;
            }
            return 0;
        }

        /// <summary>CalcRepairCost (ZzzInventory.cpp:1205).</summary>
        public static long CalcRepairCost(long ItemValue, int Durability, int MaxDurability, int Type, bool SelfRepair)
        {
            long repairGold = Math.Min(ItemValue, 400000000L);
            float percent = MaxDurability == 0 ? 0f : 1f - (float)Durability / MaxDurability;
            if (percent > 0f)
            {
                double fRoot = Math.Sqrt(repairGold);
                double fRootRoot = Math.Sqrt(fRoot);
                repairGold = (long)(3.5 * fRoot * fRootRoot * percent) + 1;
                if (Durability <= 0)
                {
                    if (Type == ITEM_DARK_HORSE_ITEM || Type == ITEM_DARK_RAVEN_ITEM)
                        repairGold *= 2;
                    else
                        repairGold = (long)(repairGold * 1.4);
                }
            }
            else
            {
                repairGold = 0;
            }

            if (SelfRepair)
                repairGold = (long)(repairGold * 2.5);

            if (repairGold >= 1000) repairGold = repairGold / 100 * 100;
            else if (repairGold >= 100) repairGold = repairGold / 10 * 10;
            return repairGold;
        }
    }
}
