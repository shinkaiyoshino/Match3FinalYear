using UnityEngine;

// Gameplay rules + timing. One asset (Assets/ScriptableObjects/Config/Match3Config.asset) is shared by
// GameMaster / BoardGameplay / BoardVisual; every number here can be tuned in the Inspector.
[CreateAssetMenu(menuName = "My Scriptable Obj/Match3 Config")]
public class Match3Config : ScriptableObject
{
    [Header("--- Score")]
    [Tooltip("Points per gem cleared by a normal match")]
    public int scorePerGem = 600;
    public int match3Multiplier = 1;
    public int match4Multiplier = 2;
    [Tooltip("Multiplier for 5+ gems and for L / T shapes")]
    public int match5Multiplier = 3;
    [Tooltip("Points per gem cleared by a special gem's blast")]
    public int scorePerBlastedGem = 300;
    [Tooltip("Each extra cascade in one move adds this much to the multiplier (0.5 = x1, x1.5, x2 ...)")]
    public float cascadeBonusStep = 0.5f;
    [Tooltip("Max cascade multiplier")]
    public float maxCascadeMultiplier = 3f;

    [Header("--- Special gems")]
    [Tooltip("Swapping a special gem with any gem fires it right away (no match needed). Untick for strict Candy Crush rules.")]
    public bool swapFiresSpecials = true;
    [Tooltip("A horizontal match-4 makes a gem that clears a COLUMN (Candy Crush style). Untick to clear along the match instead.")]
    public bool lineBombPerpendicularToMatch = true;
    [Tooltip("1 = 3x3 square, 2 = 5x5")]
    public int squareBombRadius = 1;
    [Tooltip("Square radius of the Bomb + Bomb combo")]
    public int doubleSquareBombRadius = 2;
    [Tooltip("Seekers launched by the Seeker + Seeker combo")]
    public int doubleSeekerCount = 3;
    [Tooltip("2x2 squares create a Seeker. Untick for strict 'lines only' matching.")]
    public bool squareMatchCreatesSeeker = true;

    [Header("--- Win rule / finale")]
    [Tooltip("Win as soon as the target score is reached (else play until moves run out)")]
    public bool winWhenTargetReached = true;
    [Tooltip("Leftover moves turn random gems into line bombs that fire for bonus points")]
    public bool playBonusFinale = true;
    public int finaleBonusPerMove = 500;
    [Tooltip("Max gems converted by the finale (keeps it short)")]
    public int finaleMaxConversions = 12;
    public float finaleConvertInterval = 0.22f;

    [Header("--- Help for players")]
    [Tooltip("Seconds of no input before a possible move is gently shown (0 = off)")]
    public float hintDelay = 6f;
    [Tooltip("Tap a gem, then tap a neighbour, to swap (as well as dragging)")]
    public bool allowTapToSwap = true;
    [Tooltip("Drag distance, in cells, that counts as a swipe")]
    public float dragThresholdInCells = 0.3f;

    [Header("--- Timing (seconds)")]
    public float swapDuration = 0.22f;
    public float clearDuration = 0.32f;
    [Tooltip("Delay between neighbouring gems when a blast sweeps across the board")]
    public float blastStaggerPerCell = 0.035f;
    public float mergeToSpecialDuration = 0.22f;
    [Tooltip("Fall speed, cells per second")]
    public float fallSpeed = 14f;
    public float minFallDuration = 0.18f;
    [Tooltip("Pause between blast waves (chain reactions)")]
    public float chainWaveDelay = 0.12f;
    [Tooltip("Seeker flight time")]
    public float seekerFlightDuration = 0.55f;
    public float boardBuildDuration = 0.9f;
}
