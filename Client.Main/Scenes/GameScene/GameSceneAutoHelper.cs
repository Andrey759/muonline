#nullable enable
using System;
using Client.Data.ATT;
using Client.Main.Configuration;
using Client.Main.Controls;
using Client.Main.Controls.UI.Game.Hud;
using Client.Main.Core.Models;
using Client.Main.Core.Utilities;
using Client.Main.Models;
using Client.Main.Objects;
using Microsoft.Xna.Framework;

namespace Client.Main.Scenes
{
    /// <summary>
    /// Personal server auto farm, visible in the client (unlike the server's offline leveling).
    /// <para>Auto farm (Home): the hero stays on the tile where it was turned on, casts the selected skill at the
    /// nearest monster in range (like holding the right mouse button), walks back to that tile when pushed away
    /// for a while and drinks the potions of the Q (health) and W (mana) slots below the thresholds.</para>
    /// <para>Pickup is not done here: the server picks up the drops of killed monsters, toggled by the /pick chat command.</para>
    /// </summary>
    internal sealed class GameSceneAutoHelper
    {
        private const int HealthPotionSlot = 0; // Q
        private const int ManaPotionSlot = 1;   // W
        private const double PotionIntervalMs = 1000;
        private const float AnchorTolerance = 1.5f;
        private const uint DefaultTargetRange = 4;

        private readonly GameScene _scene;

        private Vector2 _anchor;
        private ushort _anchorMapId;
        private double _awayFromAnchorSinceMs = -1;
        private double _nextHealthPotionMs;
        private double _nextManaPotionMs;
        private bool _missingPotionReported;

        public GameSceneAutoHelper(GameScene scene)
        {
            _scene = scene;
        }

        public bool FarmEnabled { get; private set; }


        private static AutoHelperSettings Settings => MuGame.AppSettings?.AutoHelper ?? new AutoHelperSettings();

        public void ToggleFarm()
        {
            var hero = _scene.Hero;
            if (FarmEnabled || hero == null || hero.IsDead)
            {
                StopFarm(FarmEnabled ? "Auto farm: OFF" : null);
                return;
            }

            FarmEnabled = true;
            _anchor = new Vector2((int)hero.Location.X, (int)hero.Location.Y);
            _anchorMapId = CurrentMapId();
            _awayFromAnchorSinceMs = -1;
            _missingPotionReported = false;
            var s = Settings;
            Say($"Auto farm: ON at ({_anchor.X}, {_anchor.Y}). Potions: Q below {s.HealthPotionPercent}% HP, W below {s.ManaPotionPercent}% MP.");
        }

        public void Update(GameTime gameTime)
        {
            if (!FarmEnabled)
                return;

            var hero = _scene.Hero;
            var world = _scene.World as WalkableWorldControl;
            if (hero == null || world == null)
                return;

            double now = gameTime.TotalGameTime.TotalMilliseconds;

            if (FarmEnabled)
            {
                if (hero.IsDead)
                {
                    StopFarm("Auto farm: OFF (the character died)");
                }
                else if (CurrentMapId() != _anchorMapId)
                {
                    StopFarm("Auto farm: OFF (the map changed)");
                }
                else
                {
                    DrinkPotions(now);
                }
            }

            if (hero.IsDead)
                return;

            if (FarmEnabled)
                UpdateFarm(hero, world, now);
        }

        private void UpdateFarm(Objects.Player.PlayerObject hero, WalkableWorldControl world, double now)
        {
            if (hero.IsMoving || hero.MovementIntent)
                return;

            if (Vector2.Distance(hero.Location, _anchor) > AnchorTolerance)
            {
                if (_awayFromAnchorSinceMs < 0)
                    _awayFromAnchorSinceMs = now;

                double delay = Settings.ReturnDelaySeconds * 1000.0;
                if (now - _awayFromAnchorSinceMs >= delay)
                {
                    hero.MoveTo(_anchor, sendToServer: true, usePathfinding: true);
                    _awayFromAnchorSinceMs = -1;
                    return;
                }
            }
            else
            {
                _awayFromAnchorSinceMs = -1;
            }

            var skill = _scene.ModernHud?.SelectedSkill;
            var skillController = _scene.SkillController;
            if (skill == null || skillController == null || hero.IsAttackOrSkillAnimationPlaying())
                return;

            var flags = world.Terrain.RequestTerrainFlag((int)hero.Location.X, (int)hero.Location.Y);
            if (flags.HasFlag(TWFlags.SafeZone))
                return;

            uint range = SkillDatabase.GetSkillRange(skill.SkillId);
            var target = FindNearestMonster(world, hero.Location, range == 0 ? DefaultTargetRange : range);
            if (target != null)
                skillController.CastSkillFromHotbar(skill, target);
        }

        private void DrinkPotions(double now)
        {
            var state = MuGame.Network?.GetCharacterState();
            var hud = _scene.ModernHud;
            if (state == null || hud == null)
                return;

            var s = Settings;
            if (now >= _nextHealthPotionMs && state.MaximumHealth > 0 &&
                state.CurrentHealth * 100 < state.MaximumHealth * (uint)s.HealthPotionPercent)
            {
                _nextHealthPotionMs = now + PotionIntervalMs;
                if (!hud.TryConsumePotionInSlot(HealthPotionSlot))
                    ReportMissingPotion("Q");
            }

            if (now >= _nextManaPotionMs && state.MaximumMana > 0 &&
                state.CurrentMana * 100 < state.MaximumMana * (uint)s.ManaPotionPercent)
            {
                _nextManaPotionMs = now + PotionIntervalMs;
                if (!hud.TryConsumePotionInSlot(ManaPotionSlot))
                    ReportMissingPotion("W");
            }
        }

        private void ReportMissingPotion(string key)
        {
            if (_missingPotionReported)
                return;

            _missingPotionReported = true;
            Say($"Auto farm: no potion for the {key} slot in the inventory.", MessageType.Error);
        }

        private static MonsterObject? FindNearestMonster(WalkableWorldControl world, Vector2 from, uint range)
        {
            MonsterObject? nearest = null;
            float best = range + 0.5f;
            var monsters = world.Monsters;
            for (int i = 0; i < monsters.Count; i++)
            {
                var monster = monsters[i];
                if (monster == null || monster.IsDead || monster.IsSummoned || monster.World != world)
                    continue;

                float distance = Vector2.Distance(from, monster.Location);
                if (distance <= best)
                {
                    best = distance;
                    nearest = monster;
                }
            }

            return nearest;
        }

        private void StopFarm(string? message)
        {
            FarmEnabled = false;
            _awayFromAnchorSinceMs = -1;
            if (message != null)
                Say(message);
        }

        private static ushort CurrentMapId() => MuGame.Network?.GetCharacterState()?.MapId ?? 0;

        private void Say(string text, MessageType type = MessageType.System)
        {
            _scene.ChatLog?.AddMessage("System", text, type);
        }
    }
}
