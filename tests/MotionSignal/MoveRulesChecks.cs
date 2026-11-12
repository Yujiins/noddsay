using System;
using Noddsay.Motion;

/// <summary>Move rules on raw landmarks: a bow needs a human-shaped skeleton (hips below the shoulders), so a garbage skeleton left on a stolen seat never counts.</summary>
internal static class MoveRulesChecks
{
    private static PoseLandmark[] Figure(double noseY, double shY, double hipY, double sw = 0.16)
    {
        var lm = new PoseLandmark[33];
        for (var i = 0; i < lm.Length; i++) lm[i] = new PoseLandmark { x = .5, y = .5, visibility = 1 };
        lm[MoveRules.NOSE] = new PoseLandmark { x = .5, y = noseY, visibility = 1 };
        lm[MoveRules.L_SH] = new PoseLandmark { x = .5 + sw / 2, y = shY, visibility = 1 };
        lm[MoveRules.R_SH] = new PoseLandmark { x = .5 - sw / 2, y = shY, visibility = 1 };
        lm[MoveRules.L_HIP] = new PoseLandmark { x = .5 + sw / 2.5, y = hipY, visibility = 1 };
        lm[MoveRules.R_HIP] = new PoseLandmark { x = .5 - sw / 2.5, y = hipY, visibility = 1 };
        lm[MoveRules.L_WR] = new PoseLandmark { x = .62, y = hipY, visibility = 1 };
        lm[MoveRules.R_WR] = new PoseLandmark { x = .38, y = hipY, visibility = 1 };
        return lm;
    }

    private static bool Bow(PoseLandmark[] lm)
    {
        var hit = new bool[8];
        MoveRules.Frame(MoveRules.Body(lm, 9.0 / 16), 0, hit);
        return hit[(int)MoveKind.Bow];
    }

    public static void Run(Action<bool, string> check)
    {
        // standing: nose well above the shoulders, torso 1.4 shoulder widths → not a bow
        check(!Bow(Figure(0.20, 0.35, 0.75)), "bow: a standing figure is not a bow");
        // a bow toward the camera: nose below the shoulder line, torso short — hips still below the shoulders
        check(Bow(Figure(0.50, 0.45, 0.59)), "bow: head below the shoulders with a short torso is a bow");
        // a deep bow where the shoulders dip just under the hips (11-12: −0.11 shoulder widths) still counts
        check(Bow(Figure(0.62, 0.55, 0.53)), "bow: shoulders dipping slightly below the hips (deep bow toward the camera) still counts");
        // garbage skeleton on a stolen seat (11-12 1P 222 s): nose 0.72, shoulders 0.69, hips 0.51 — hips 1.3 widths above the shoulders → never a bow
        var garbage = Figure(0.72, 0.69, 0.51, 0.08);
        check(!Bow(garbage), "bow: a skeleton whose hips sit above its shoulders is not a person shape and never a bow");
        var near = MoveRules.Near(MoveRules.Body(garbage, 9.0 / 16), 0, MoveKind.Bow, MoveThresholds.Default);
        check(near.Cond == "BowHip", $"bow: the near-miss names the hip check for that skeleton ({near.Cond})");
        // the threshold is a tunable like the others (replay bench can sweep it)
        var t = MoveThresholds.Default.Clone();
        check(t.TryGet("BowHip", out var v) && Math.Abs(v - MoveRules.BowHip) < 1e-9 && t.TrySet("BowHip", -5) && !Bow(garbage) && FrameWith(garbage, t),
            "bow: BowHip is a named threshold; loosening it in a copy lets the garbage through there only");
    }

    private static bool FrameWith(PoseLandmark[] lm, MoveThresholds t)
    {
        var hit = new bool[8];
        MoveRules.Frame(MoveRules.Body(lm, 9.0 / 16), 0, hit, t);
        return hit[(int)MoveKind.Bow];
    }
}
