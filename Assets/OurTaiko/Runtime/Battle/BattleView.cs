using UnityEngine;

namespace OurTaiko.Battle
{
    // OurTaikoView_Web has no 演奏バトル (BattleMode, Play.RPG). PlayerLane, shared with the game, can
    // hand its hit effects to a battle's view (PlayerLane.UseBattleHitEffects); nothing here ever
    // makes one, so the lane always draws its own.
    public sealed class BattleView
    {
        BattleView() { }
        internal void SpawnArc(NoteKind kind, bool balloon, double time, Vector2 shift) { }
    }
}
