using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Client.Main;
using Client.Main.Controls.UI;
using Client.Main.Controls.UI.Game.Quest;
using Client.Main.Controllers;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;
using Client.Main.Models;
using Client.Main.Networking.Services;
using Client.Main.Scenes;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.Network.Packets;
using MUnique.OpenMU.Network.Packets.ServerToClient;

namespace Client.Main.Networking.PacketHandling.Handlers
{
    /// <summary>
    /// Handles legacy quest packets (A1/A2/A3/A4) which include classic class-change quests (Sebina/Marlon/Devin).
    /// </summary>
    public class LegacyQuestHandler : IGamePacketHandler
    {
        private readonly ILogger<LegacyQuestHandler> _logger;
        private readonly CharacterState _characterState;
        private readonly CharacterService _characterService;

        /// <summary>
        /// The kill counts of the quests with monster kill requirements (Devin's stages 5 and 6) by quest index and
        /// monster number, as the server sends them right after the quest dialog (LegacyQuestMonsterKillInfo).
        /// </summary>
        private readonly ConcurrentDictionary<byte, IReadOnlyDictionary<int, int>> _monsterKills = new();

        public LegacyQuestHandler(
            ILoggerFactory loggerFactory,
            CharacterState characterState,
            CharacterService characterService)
        {
            _logger = loggerFactory.CreateLogger<LegacyQuestHandler>();
            _characterState = characterState;
            _characterService = characterService;
        }

        [PacketHandler(0xA1, PacketRouter.NoSubCode)] // LegacyQuestStateDialog
        public Task HandleLegacyQuestStateDialogAsync(Memory<byte> packet)
        {
            try
            {
                var dialog = new LegacyQuestStateDialog(packet);
                byte questIndex = dialog.QuestIndex;

                int group = questIndex / 4;
                if (group is >= 0 and < 2)
                {
                    _characterState.UpdateLegacyQuestStateGroup(questIndex, dialog.State);
                }

                ShowLegacyQuestDialog(questIndex);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing LegacyQuestStateDialog packet.");
            }

            return Task.CompletedTask;
        }

        /// <summary>
        /// Shows the dialog of a legacy quest with Continue/Close, as when talking to its NPC. Continue sends the
        /// proceed request when the client side requirements are met.
        /// </summary>
        private void ShowLegacyQuestDialog(byte questIndex)
        {
            var state = _characterState.GetLegacyQuestState(questIndex);
            CheckAllRequirements(questIndex, _characterState, GetKills(questIndex), out var blockReason);

            var questData = BuildQuestData(questIndex, state, _characterState, blockReason, GetKills(questIndex));

            MuGame.ScheduleOnMainThread(() =>
            {
                bool shouldSendCloseNpc = true;
                var questDialog = QuestDialogControl.Instance;

                // Always show two buttons for legacy quests (Continue/Close)
                // Only show single OK for completed quests
                bool isCompleted = state == LegacyQuestState.Complete;

                _logger.LogInformation("Quest dialog: questIndex={QuestIndex}, state={State}, isCompleted={IsCompleted}",
                    questIndex, state, isCompleted);

                questDialog.ShowQuest(
                    questData,
                    canProceed: !isCompleted, // Two buttons unless completed
                    onAccept: () =>
                    {
                        _logger.LogInformation("onAccept callback invoked! isCompleted={IsCompleted}", isCompleted);

                        try
                        {
                            if (!isCompleted)
                            {
                                // SourceMain behavior: don't send proceed when requirements are missing.
                                // This prevents the NPC dialog from getting stuck "open" on the server.
                                if (!CheckAllRequirements(questIndex, _characterState, GetKills(questIndex), out var requirementError))
                                {
                                    shouldSendCloseNpc = true;
                                    if (!string.IsNullOrWhiteSpace(requirementError))
                                    {
                                        MuGame.ScheduleOnMainThread(() => RequestDialog.ShowInfo(requirementError));
                                    }
                                    return;
                                }

                                // Requirements met -> proceed (keep NPC dialog open until server responds).
                                shouldSendCloseNpc = false;
                                _logger.LogInformation("Sending LegacyQuestProceedRequest for questIndex={QuestIndex}", questIndex);
                                Task.Run(async () =>
                                {
                                    try
                                    {
                                        await _characterService.SendLegacyQuestProceedRequestAsync(questIndex);
                                        _logger.LogInformation("LegacyQuestProceedRequest sent successfully");
                                    }
                                    catch (Exception ex)
                                    {
                                        _logger.LogError(ex, "Error in SendLegacyQuestProceedRequestAsync");
                                    }
                                });
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Error in onAccept callback");
                        }
                    },
                    onReject: null);

                AttachNpcCloseOnQuestDialogClosed(questDialog, () => shouldSendCloseNpc);
            });
        }

        [PacketHandler(0xA2, PacketRouter.NoSubCode)] // LegacySetQuestStateResponse
        public Task HandleLegacySetQuestStateResponseAsync(Memory<byte> packet)
        {
            try
            {
                var res = new LegacySetQuestStateResponse(packet);
                _characterState.UpdateLegacyQuestStateGroup(res.QuestIndex, res.NewState);

                if (res.Result == 0 && _characterState.GetLegacyQuestState(res.QuestIndex) == LegacyQuestState.Complete)
                {
                    // The stage was handed in. Show what comes next, as talking to the NPC again would: the next stage
                    // of this NPC, or that the quest is done. Showing the finished stage again only listed its
                    // requirements with the items and zen already taken.
                    MuGame.ScheduleOnMainThread(() =>
                    {
                        var scene = MuGame.Instance?.ActiveScene as GameScene;
                        scene?.ChatLog?.AddMessage("System", "Quest: stage completed.", MessageType.System);
                    });

                    if (GetNextStage(res.QuestIndex, _characterState) is { } nextStage
                        && _characterState.GetLegacyQuestState(nextStage) == LegacyQuestState.Inactive)
                    {
                        ShowLegacyQuestDialog(nextStage);
                    }
                    else
                    {
                        var completedData = new QuestDialogControl.QuestData
                        {
                            QuestIndex = res.QuestIndex,
                            Title = GetQuestTitle(res.QuestIndex),
                            NpcName = GetNpcName(res.QuestIndex),
                            Description = "Quest completed.",
                            StateText = FormatState(LegacyQuestState.Complete),
                            State = LegacyQuestState.Complete,
                            CanProceed = false
                        };

                        MuGame.ScheduleOnMainThread(() =>
                        {
                            var questDialog = QuestDialogControl.Instance;
                            questDialog.ShowInfo(completedData);
                            AttachNpcCloseOnQuestDialogClosed(questDialog, shouldSendCloseNpc: null);
                        });
                    }
                }
                else if (res.Result == 0)
                {
                    var state = _characterState.GetLegacyQuestState(res.QuestIndex);
                    var questData = BuildQuestData(res.QuestIndex, state, _characterState, null, GetKills(res.QuestIndex));

                    MuGame.ScheduleOnMainThread(() =>
                    {
                        var scene = MuGame.Instance?.ActiveScene as GameScene;
                        scene?.ChatLog?.AddMessage("System", "Quest: progress updated.", MessageType.System);

                        var questDialog = QuestDialogControl.Instance;
                        questDialog.ShowInfo(questData);
                        AttachNpcCloseOnQuestDialogClosed(questDialog, shouldSendCloseNpc: null);
                    });
                }
                else
                {
                    MuGame.ScheduleOnMainThread(() =>
                    {
                        var errorData = new QuestDialogControl.QuestData
                        {
                            QuestIndex = res.QuestIndex,
                            Title = GetQuestTitle(res.QuestIndex),
                            NpcName = GetNpcName(res.QuestIndex),
                            Description = $"Quest action failed (code {res.Result}).\\nPlease check requirements (Zen/items/level).",
                            StateText = "Failed",
                            State = LegacyQuestState.Undefined,
                            CanProceed = false
                        };
                        var questDialog = QuestDialogControl.Instance;
                        questDialog.ShowInfo(errorData);
                        AttachNpcCloseOnQuestDialogClosed(questDialog, shouldSendCloseNpc: null);
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing LegacySetQuestStateResponse packet.");
            }

            return Task.CompletedTask;
        }

        [PacketHandler(0xA3, PacketRouter.NoSubCode)] // LegacyQuestReward
        public Task HandleLegacyQuestRewardAsync(Memory<byte> packet)
        {
            try
            {
                var reward = new LegacyQuestReward(packet);
                ushort maskedId = (ushort)(reward.PlayerId & 0x7FFF);

                if (maskedId != (_characterState.Id & 0x7FFF))
                {
                    return Task.CompletedTask;
                }

                string msg = reward.Reward switch
                {
                    LegacyQuestReward.QuestRewardType.LevelUpPoints => $"Quest reward: +{reward.Count} stat points.",
                    LegacyQuestReward.QuestRewardType.CharacterEvolutionFirstToSecond => "Quest reward: class change (1st → 2nd).",
                    LegacyQuestReward.QuestRewardType.LevelUpPointsPerLevelIncrease => $"Quest reward: bonus points per level (value={reward.Count}).",
                    LegacyQuestReward.QuestRewardType.ComboSkill => "Quest reward: combo skill unlocked.",
                    LegacyQuestReward.QuestRewardType.CharacterEvolutionSecondToThird => "Quest reward: class change (2nd → 3rd).",
                    _ => $"Quest reward: {reward.Reward} (value={reward.Count})."
                };
                bool playRewardSound = reward.Reward is
                    LegacyQuestReward.QuestRewardType.LevelUpPoints or
                    LegacyQuestReward.QuestRewardType.CharacterEvolutionFirstToSecond or
                    LegacyQuestReward.QuestRewardType.LevelUpPointsPerLevelIncrease or
                    LegacyQuestReward.QuestRewardType.ComboSkill or
                    LegacyQuestReward.QuestRewardType.CharacterEvolutionSecondToThird;

                // The server changed the class already; mirror it, otherwise the client keeps
                // showing the old class until the next login. 2nd class sets bit 1, 3rd class bit 0.
                CharacterClassNumber? evolvedClass = reward.Reward switch
                {
                    LegacyQuestReward.QuestRewardType.CharacterEvolutionFirstToSecond => (CharacterClassNumber)((byte)_characterState.Class | 0x02),
                    LegacyQuestReward.QuestRewardType.CharacterEvolutionSecondToThird => (CharacterClassNumber)((byte)_characterState.Class | 0x01),
                    _ => null,
                };

                MuGame.ScheduleOnMainThread(() =>
                {
                    if (evolvedClass is { } newClass && System.Enum.IsDefined(newClass) && newClass != _characterState.Class)
                    {
                        _characterState.Class = newClass;
                        _characterState.RaiseEquipmentChanged();
                    }

                    var scene = MuGame.Instance?.ActiveScene as GameScene;
                    scene?.ChatLog?.AddMessage("System", msg, MessageType.System);
                    if (scene?.Hero != null && playRewardSound)
                        SoundController.Instance.PlayBuffer("Sound/nMalonSkillMaster.wav");
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing LegacyQuestReward packet.");
            }

            return Task.CompletedTask;
        }

        [PacketHandler(0xA4, 0x00)] // LegacyQuestMonsterKillInfo
        public Task HandleLegacyQuestMonsterKillInfoAsync(Memory<byte> packet)
        {
            try
            {
                var info = new LegacyQuestMonsterKillInfo(packet);
                byte questIndex = info.QuestIndex;
                var required = GetRequiredKills(questIndex);
                if (required.Length == 0)
                {
                    return Task.CompletedTask;
                }

                // Up to five pairs of monster number and kill count (4 bytes each) from offset 8; unused pairs are zero.
                var span = packet.Span;
                var kills = new Dictionary<int, int>();
                for (int offset = 8; offset + 8 <= span.Length; offset += 8)
                {
                    int monster = (int)BinaryPrimitives.ReadUInt32LittleEndian(span[offset..]);
                    if (Array.Exists(required, r => r.Monster == monster))
                    {
                        kills[monster] = (int)BinaryPrimitives.ReadUInt32LittleEndian(span[(offset + 4)..]);
                    }
                }

                _monsterKills[questIndex] = kills;
                _logger.LogInformation("LegacyQuestMonsterKillInfo: QuestIndex={QuestIndex}, Kills={Kills}", questIndex,
                    string.Join(", ", kills.Select(k => $"{k.Key}:{k.Value}")));

                // The dialog was shown before the counts arrived: show them in it.
                var state = _characterState.GetLegacyQuestState(questIndex);
                CheckAllRequirements(questIndex, _characterState, kills, out var blockReason);
                var questData = BuildQuestData(questIndex, state, _characterState, blockReason, kills);
                MuGame.ScheduleOnMainThread(() => QuestDialogControl.Instance.UpdateQuestData(questData));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing LegacyQuestMonsterKillInfo packet.");
            }

            return Task.CompletedTask;
        }

        private static QuestDialogControl.QuestData BuildQuestData(byte questIndex, LegacyQuestState state, CharacterState characterState, string blockReason, IReadOnlyDictionary<int, int> kills)
        {
            var requirements = new List<QuestDialogControl.QuestRequirement>();
            var requiredItems = new List<QuestDialogControl.QuestItem>();

            // The progress of a taken stage first: the monsters to defeat ("?" until the server sent the counts).
            if (state == LegacyQuestState.Active)
            {
                foreach (var (monster, count) in GetRequiredKills(questIndex))
                {
                    int? current = kills != null ? kills.GetValueOrDefault(monster) : null;
                    requirements.Add(new QuestDialogControl.QuestRequirement
                    {
                        Label = $"Defeat {GetMonsterName(monster)}",
                        CurrentValue = current.HasValue ? Math.Min(current.Value, count).ToString() : "?",
                        RequiredValue = count.ToString(),
                        IsMet = current >= count
                    });
                }
            }

            if (TryGetRequirements(questIndex, out var minLevel, out var minZen, out var prerequisiteQuestIndex, out var prerequisiteState))
            {
                // Level requirement
                if (minLevel > 0)
                {
                    requirements.Add(new QuestDialogControl.QuestRequirement
                    {
                        Label = "Level",
                        CurrentValue = characterState.Level.ToString(),
                        RequiredValue = minLevel.ToString(),
                        IsMet = characterState.Level >= minLevel
                    });
                }

                // Zen requirement
                if (minZen > 0)
                {
                    requirements.Add(new QuestDialogControl.QuestRequirement
                    {
                        Label = "Zen",
                        CurrentValue = FormatZen((uint)characterState.InventoryZen),
                        RequiredValue = FormatZen(minZen),
                        IsMet = characterState.InventoryZen >= minZen
                    });
                }

                // Prerequisite quest requirement
                if (prerequisiteQuestIndex.HasValue)
                {
                    var prereqState = characterState.GetLegacyQuestState(prerequisiteQuestIndex.Value);
                    requirements.Add(new QuestDialogControl.QuestRequirement
                    {
                        Label = $"Quest: {GetQuestTitle(prerequisiteQuestIndex.Value)}",
                        CurrentValue = FormatState(prereqState),
                        RequiredValue = FormatState(prerequisiteState),
                        IsMet = prereqState == prerequisiteState
                    });
                }
            }

            // Get required items for this quest and check inventory
            var questItems = GetQuestItems(questIndex, characterState);
            foreach (var item in questItems)
            {
                item.CurrentCount = CountItemsInInventory(characterState, item.Group, item.Id);
                requiredItems.Add(item);
            }

            return new QuestDialogControl.QuestData
            {
                QuestIndex = questIndex,
                Title = GetQuestTitle(questIndex),
                NpcName = GetNpcName(questIndex),
                Description = GetQuestDescription(questIndex),
                StateText = FormatState(state),
                State = state,
                Requirements = requirements,
                RequiredItems = requiredItems,
                CanProceed = state != LegacyQuestState.Complete && state != LegacyQuestState.Undefined,
                BlockReason = blockReason
            };
        }

        /// <summary>
        /// Gets the next stage at the same NPC after a finished one, if the class has it: Sebina 0 → 1, Marlon 2 → 3
        /// (the Dark Stone only for knights), Devin 4 → 5 → 6.
        /// </summary>
        private static byte? GetNextStage(byte questIndex, CharacterState characterState) => questIndex switch
        {
            0 => 1,
            2 when characterState.Class is CharacterClassNumber.DarkKnight or CharacterClassNumber.BladeKnight
                or CharacterClassNumber.BladeMaster => 3,
            4 => 5,
            5 => 6,
            _ => null
        };

        private static string GetQuestTitle(byte questIndex) => questIndex switch
        {
            0 => "Sebina: Scroll of Emperor",
            1 => "Sebina: Three Treasures of Mu",
            2 => "Marlon: Ring of Glory",
            3 => "Marlon: Dark Stone",
            4 => "Devin: Certificate of Strength",
            5 => "Devin: Infiltration of Barracks of Balgass",
            6 => "Devin: Into The Darkness (Balgass Refuge)",
            _ => $"Legacy Quest #{questIndex}"
        };

        private static string GetQuestDescription(byte questIndex) => questIndex switch
        {
            0 =>
                "Pay Zen to hear the story, then hunt and find the Scroll of Emperor.\\n" +
                "Bring it back to Sebina to proceed.",
            1 =>
                "Pay Zen to receive the task.\\n" +
                "Find the appropriate treasure for your class and return to Sebina.\\n" +
                "Reward: class change (1st -> 2nd).",
            2 =>
                "Pay Zen to accept the quest.\\n" +
                "Find the Ring of Glory and return to Marlon.",
            3 =>
                "After completing the Ring of Glory quest, find the Dark Stone and return to Marlon.\\n" +
                "Reward: combo skill (for eligible classes).",
            4 =>
                "Bring the required items to Priest Devin and pay Zen to proceed.",
            5 =>
                "Enter the Barracks of Balgass and defeat the required monsters.\\n" +
                "Reward: additional stat points.",
            6 =>
                "Enter the Refuge of Balgass and defeat the Dark Elf (Hero).\\n" +
                "Reward: class change (2nd -> 3rd) + additional stat points.",
            _ => "No description for this quest in this client."
        };

        private static string GetNpcName(byte questIndex) => questIndex switch
        {
            0 or 1 => "Priestess Sevina",
            2 or 3 => "Marlon",
            4 or 5 or 6 => "Priest Devin",
            _ => "Unknown NPC"
        };

        /// <summary>
        /// Gets the required quest items for a specific quest, based on character class.
        /// These are classic MU Season 6 quest items.
        /// </summary>
        private static List<QuestDialogControl.QuestItem> GetQuestItems(byte questIndex, CharacterState characterState)
        {
            var items = new List<QuestDialogControl.QuestItem>();

            // Quest item group is 14 for most quest items
            const byte questItemGroup = 14;

            switch (questIndex)
            {
                case 0: // Sebina - Scroll of Emperor
                    items.Add(CreateQuestItem(
                        requiredCount: 1,
                        fallbackGroup: questItemGroup,
                        fallbackId: 19,
                        "Scroll of the Emperor",
                        "Scroll of Emperor"));
                    break;

                case 1: // Sebina - Three Treasures (class-specific)
                    // Get class-specific treasure item
                    var classItem = GetClassSpecificTreasure(characterState);
                    if (classItem != null)
                    {
                        items.Add(classItem);
                    }
                    break;

                case 2: // Marlon - Ring of Glory
                    items.Add(CreateQuestItem(
                        requiredCount: 1,
                        fallbackGroup: 13,
                        fallbackId: 20,
                        "Ring of Glory",
                        "Ring of Honor"));
                    break;

                case 3: // Marlon - Dark Stone
                    items.Add(CreateQuestItem(
                        requiredCount: 1,
                        fallbackGroup: questItemGroup,
                        fallbackId: 31,
                        "Dark Stone"));
                    break;

                case 4: // Devin - Certificate of Strength (items vary by server)
                    // Common items: Flame of Death Beam Knight or similar
                    items.Add(CreateQuestItem(
                        requiredCount: 1,
                        fallbackGroup: questItemGroup,
                        fallbackId: 20,
                        "Flame of Death Beam Knight",
                        "Death-beam Knight Flame",
                        "Death Beam Knight Flame"));
                    items.Add(CreateQuestItem(
                        requiredCount: 1,
                        fallbackGroup: questItemGroup,
                        fallbackId: 21,
                        "Horn of Hell Maine",
                        "Hell-Miner Horn"));
                    items.Add(CreateQuestItem(
                        requiredCount: 1,
                        fallbackGroup: questItemGroup,
                        fallbackId: 22,
                        "Feather of Dark Phoenix",
                        "Dark Phoenix Feather"));
                    break;

                // Quests 5 and 6 are monster-kill quests, no items required
            }

            return items;
        }

        private static QuestDialogControl.QuestItem CreateQuestItem(int requiredCount, byte fallbackGroup, short fallbackId, params string[] candidateNames)
        {
            if (candidateNames != null)
            {
                foreach (string name in candidateNames)
                {
                    if (ItemDatabase.TryGetItemDefinitionByName(name, out var def) && def != null)
                    {
                        return new QuestDialogControl.QuestItem
                        {
                            Name = def.Name,
                            Group = (byte)def.Group,
                            Id = (short)def.Id,
                            RequiredCount = requiredCount
                        };
                    }
                }
            }

            return new QuestDialogControl.QuestItem
            {
                Name = candidateNames?.FirstOrDefault() ?? "Unknown Item",
                Group = fallbackGroup,
                Id = fallbackId,
                RequiredCount = requiredCount
            };
        }

        /// <summary>
        /// Gets the class-specific treasure item for the Sebina quest (quest 1).
        /// </summary>
        private static QuestDialogControl.QuestItem GetClassSpecificTreasure(CharacterState characterState)
        {
            const byte questItemGroup = 14;

            // CharacterClassNumber values are not grouped by 0x10 (e.g. DarkKnight=4, BladeKnight=6, ...).
            // Use the enum directly to avoid mis-detecting class tribe (DK showing wizard items etc).
            return characterState.Class switch
            {
                CharacterClassNumber.DarkWizard or
                CharacterClassNumber.SoulMaster or
                CharacterClassNumber.GrandMaster
                    => CreateQuestItem(1, questItemGroup, 18,
                        "Soul of Wizard",
                        "Soul Shard of Wizard",
                        "Soul of the Wizard",
                        "Soul Shard of the Wizard"),

                CharacterClassNumber.DarkKnight or
                CharacterClassNumber.BladeKnight or
                CharacterClassNumber.BladeMaster
                    => CreateQuestItem(1, questItemGroup, 17, "Broken Sword"),

                CharacterClassNumber.FairyElf or
                CharacterClassNumber.MuseElf or
                CharacterClassNumber.HighElf
                    => CreateQuestItem(1, questItemGroup, 16, "Tear of Elf", "Tear of the Elf"),

                CharacterClassNumber.Summoner or
                CharacterClassNumber.BloodySummoner or
                CharacterClassNumber.DimensionMaster
                    => CreateQuestItem(1, questItemGroup, 68, "Abyssal Eye", "Eye of Abyssal"),

                _ => null
            };
        }

        /// <summary>
        /// Counts how many items of a specific type are in the character's inventory.
        /// </summary>
        private static int CountItemsInInventory(CharacterState characterState, byte group, short id)
        {
            var inventory = characterState.GetInventoryItems();
            int count = 0;

            foreach (var kv in inventory)
            {
                var itemData = kv.Value;
                if (itemData == null || itemData.Length < 3)
                    continue;

                if (ItemDatabase.TryGetItemGroupAndNumber(itemData, out var itemGroup, out var itemId)
                    && itemGroup == group
                    && itemId == id)
                {
                    // For stackable items, durability represents count
                    byte durability = ItemDatabase.GetItemDurability(itemData);
                    count += durability > 0 ? durability : 1;
                }
            }

            return count;
        }

        /// <summary>
        /// Checks all requirements including level, zen, prerequisite quest, and required items (only for Active quests).
        /// For Inactive quests, only check prerequisites (level/zen/prerequisite quest), not items.
        /// For Active quests, also check required items.
        /// </summary>
        private static bool CheckAllRequirements(byte questIndex, CharacterState characterState, IReadOnlyDictionary<int, int> kills, out string blockReason)
        {
            blockReason = null;

            // Check basic requirements (level, zen, prerequisite)
            if (!CheckRequirements(questIndex, characterState, out var basicError))
            {
                blockReason = basicError;
                return false;
            }

            // Only check required items for Active quests (already accepted, need to complete)
            // For Inactive quests (not yet accepted), don't check items
            var state = characterState.GetLegacyQuestState(questIndex);
            if (state == LegacyQuestState.Active)
            {
                var requiredItems = GetQuestItems(questIndex, characterState);
                foreach (var item in requiredItems)
                {
                    int count = CountItemsInInventory(characterState, item.Group, item.Id);
                    if (count < item.RequiredCount)
                    {
                        blockReason = $"Missing item: {item.Name}";
                        return false;
                    }
                }

                // Unknown counts (no LegacyQuestMonsterKillInfo yet) don't block: the server checks them anyway.
                foreach (var (monster, count) in GetRequiredKills(questIndex))
                {
                    if (kills != null && kills.GetValueOrDefault(monster) < count)
                    {
                        blockReason = $"Defeat {GetMonsterName(monster)}: {kills.GetValueOrDefault(monster)}/{count}";
                        return false;
                    }
                }
            }

            return true;
        }

        private IReadOnlyDictionary<int, int> GetKills(byte questIndex) =>
            _monsterKills.TryGetValue(questIndex, out var kills) ? kills : null;

        /// <summary>
        /// Gets the monsters which a stage requires to defeat, as the server's quest definitions (Devin: stage 5 needs
        /// 20 Balram, Death Spirit and Soram (Trainee Soldier) of the Barracks of Balgass, stage 6 the Dark Elf of the Refuge).
        /// </summary>
        private static (int Monster, int Count)[] GetRequiredKills(byte questIndex) => questIndex switch
        {
            5 => new[] { (409, 20), (410, 20), (411, 20) },
            6 => new[] { (412, 1) },
            _ => Array.Empty<(int, int)>()
        };

        /// <summary>The monster name without its variant, e.g. "Balram" for "Balram (Trainee Soldier)".</summary>
        private static string GetMonsterName(int monster)
        {
            var name = NpcDatabase.GetNpcName((ushort)monster);
            int variant = name.IndexOf(" (", StringComparison.Ordinal);
            return variant > 0 ? name[..variant] : name;
        }

        private static string FormatState(LegacyQuestState state) => state switch
        {
            LegacyQuestState.Inactive => "Inactive",
            LegacyQuestState.Active => "In progress",
            LegacyQuestState.Complete => "Completed",
            LegacyQuestState.Undefined => "Unavailable",
            _ => state.ToString()
        };

        private static bool CheckRequirements(byte questIndex, CharacterState characterState, out string error)
        {
            error = string.Empty;
            if (!TryGetRequirements(questIndex, out var minLevel, out var minZen, out var prerequisiteQuestIndex, out var prerequisiteState))
            {
                return true;
            }

            if (minLevel > 0 && characterState.Level < minLevel)
            {
                error = $"Requirement not met: Level {minLevel}+ required.";
                return false;
            }

            if (minZen > 0 && characterState.InventoryZen < minZen)
            {
                error = $"Requirement not met: {FormatZen(minZen)} Zen required.";
                return false;
            }

            if (prerequisiteQuestIndex.HasValue)
            {
                var st = characterState.GetLegacyQuestState(prerequisiteQuestIndex.Value);
                if (st != prerequisiteState)
                {
                    error = $"Requirement not met: {GetQuestTitle(prerequisiteQuestIndex.Value)} must be {FormatState(prerequisiteState)}.";
                    return false;
                }
            }

            return true;
        }

        private static bool TryGetRequirements(
            byte questIndex,
            out ushort minLevel,
            out uint minZen,
            out byte? prerequisiteQuestIndex,
            out LegacyQuestState prerequisiteState)
        {
            minLevel = 0;
            minZen = 0;
            prerequisiteQuestIndex = null;
            prerequisiteState = LegacyQuestState.Complete;

            // These are the classic values used by the original client for the legacy class change quests.
            // Servers can vary, but client-side checks should match the common S6 flow.
            switch (questIndex)
            {
                case 0: // Sebina - story token
                    minLevel = 150;
                    minZen = 1_000_000;
                    return true;
                case 1: // Sebina - treasures
                    minLevel = 150;
                    minZen = 2_000_000;
                    prerequisiteQuestIndex = 0;
                    prerequisiteState = LegacyQuestState.Complete;
                    return true;
                case 2: // Marlon - ring
                    minLevel = 220;
                    minZen = 3_000_000;
                    return true;
                case 3: // Marlon - dark stone / combo
                    minLevel = 220;
                    minZen = 2_000_000;
                    prerequisiteQuestIndex = 2;
                    prerequisiteState = LegacyQuestState.Complete;
                    return true;
                case 4: // Devin part 1
                    minLevel = 380;
                    minZen = 5_000_000;
                    return true;
                case 5: // Devin part 2
                    minLevel = 400;
                    minZen = 7_000_000;
                    prerequisiteQuestIndex = 4;
                    prerequisiteState = LegacyQuestState.Complete;
                    return true;
                case 6: // Devin part 3
                    minLevel = 400;
                    minZen = 10_000_000;
                    prerequisiteQuestIndex = 5;
                    prerequisiteState = LegacyQuestState.Complete;
                    return true;
                default:
                    return false;
            }
        }

        private static string FormatZen(uint zen)
        {
            if (zen >= 1_000_000_000) return $"{zen / 1_000_000_000d:0.##}B";
            if (zen >= 1_000_000) return $"{zen / 1_000_000d:0.##}M";
            if (zen >= 1_000) return $"{zen / 1_000d:0.##}K";
            return zen.ToString();
        }

        private void AttachNpcCloseOnQuestDialogClosed(QuestDialogControl dialog, Func<bool> shouldSendCloseNpc)
        {
            if (dialog == null)
            {
                return;
            }

            // This dialog exists because the server opened an NPC dialog (F9) and sent a legacy quest dialog (A1).
            // Ensure we always inform the server when the user closes our UI.
            void OnDialogClosed()
            {
                dialog.DialogClosed -= OnDialogClosed;

                if (shouldSendCloseNpc?.Invoke() == false)
                {
                    return;
                }

                _ = _characterService.SendCloseNpcRequestAsync();
            }

            dialog.DialogClosed += OnDialogClosed;
        }
    }
}
