using System;
using System.Collections.Generic;

namespace HouseSim.Simulation
{
    public enum PenetrationStatus
    {
        ReusePreReserved,
        CompliantWebZone,
        RiskWarning
    }

    [Flags]
    public enum PenetrationRiskFlag
    {
        None = 0,
        OutOfBeamBounds = 1 << 0,
        InSupportZone = 1 << 1,
        HitsBottomRebar = 1 << 2,
        HitsTopRebar = 1 << 3,
        ExceedsMaxDiameter = 1 << 4,
        InsufficientHoleSpacing = 1 << 5
    }

    public readonly struct ExistingBeamHole
    {
        public readonly int OffsetAlongSpanMm, CenterYMm, DiameterMm;

        public ExistingBeamHole(int offsetAlongSpanMm, int centerYMm, int diameterMm)
        {
            OffsetAlongSpanMm = offsetAlongSpanMm;
            CenterYMm = centerYMm;
            DiameterMm = diameterMm;
        }
    }

    public sealed class PenetrationAssessment
    {
        public readonly string BeamId;
        public readonly PenetrationStatus Status;
        public readonly PenetrationRiskFlag Risks;
        public readonly string MatchedReservedHoleId;
        public readonly string Summary;
        public readonly string AlternativeAdvice;
        public readonly int UnderBeamClearHeightMm;

        public bool RequiresRiskConfirmation => Status == PenetrationStatus.RiskWarning;

        public PenetrationAssessment(
            string beamId,
            PenetrationStatus status,
            PenetrationRiskFlag risks,
            string matchedReservedHoleId,
            string summary,
            string alternativeAdvice,
            int underBeamClearHeightMm)
        {
            BeamId = beamId ?? string.Empty;
            Status = status;
            Risks = risks;
            MatchedReservedHoleId = matchedReservedHoleId ?? string.Empty;
            Summary = summary ?? string.Empty;
            AlternativeAdvice = alternativeAdvice ?? string.Empty;
            UnderBeamClearHeightMm = underBeamClearHeightMm;
        }
    }

    public readonly struct PenetrationRiskDecision
    {
        public readonly string BeamId;
        public readonly int OffsetAlongSpanMm, CenterYMm, DiameterMm;
        public readonly PenetrationRiskFlag Risks;
        public readonly bool AcceptedByPlayer;
        public readonly string Note;

        public PenetrationRiskDecision(
            string beamId,
            int offsetAlongSpanMm,
            int centerYMm,
            int diameterMm,
            PenetrationRiskFlag risks,
            bool acceptedByPlayer,
            string note)
        {
            BeamId = beamId ?? string.Empty;
            OffsetAlongSpanMm = offsetAlongSpanMm;
            CenterYMm = centerYMm;
            DiameterMm = diameterMm;
            Risks = risks;
            AcceptedByPlayer = acceptedByPlayer;
            Note = note ?? string.Empty;
        }
    }

    public readonly struct WallActionResult
    {
        public readonly string WallId;
        public readonly WallAction Action;
        public readonly bool Allowed;
        public readonly string Reason;

        public WallActionResult(string wallId, WallAction action, bool allowed, string reason)
        {
            WallId = wallId ?? string.Empty;
            Action = action;
            Allowed = allowed;
            Reason = reason ?? string.Empty;
        }
    }

    public static class StructureRules
    {
        public const int PreReservedMatchToleranceMm = 40;

        public static int CalculateUnderBeamClearHeightMm(
            BeamSegment beam,
            int ductHeightMm = 120,
            int ceilingFinishThicknessMm = 50) =>
            beam.BottomMm - ductHeightMm - ceilingFinishThicknessMm;

        public static int GetHoleOffsetAlongSpanMm(BeamSegment beam, PreReservedHole hole) =>
            beam.AlongX ? hole.CenterXMm - beam.Bounds.West : hole.CenterZMm - beam.Bounds.South;

        public static PenetrationAssessment EvaluateBeamPenetration(
            string beamId,
            int offsetAlongSpanMm,
            int centerYMm,
            int diameterMm,
            ExistingBeamHole[] existingHoles = null,
            int underBeamDuctHeightMm = 120,
            int ceilingFinishThicknessMm = 50)
        {
            if (!ApartmentStructure.TryGetBeam(beamId, out BeamSegment beam))
            {
                return new PenetrationAssessment(
                    beamId,
                    PenetrationStatus.RiskWarning,
                    PenetrationRiskFlag.OutOfBeamBounds,
                    string.Empty,
                    $"未找到梁标识「{beamId}」，无法核验穿梁位置与配筋安全区。",
                    "请先核对结构梁分布，或优先规划绕梁/梁下过梁器方案。",
                    0);
            }

            int underBeamClearHeightMm = CalculateUnderBeamClearHeightMm(
                beam,
                underBeamDuctHeightMm,
                ceilingFinishThicknessMm);

            PreReservedHole[] reservedHoles = ApartmentStructure.GetHolesForHost(beam.Id);
            if (diameterMm > 0)
            {
                foreach (PreReservedHole hole in reservedHoles)
                {
                    int holeOffsetMm = GetHoleOffsetAlongSpanMm(beam, hole);
                    if (diameterMm <= hole.DiameterMm
                        && Math.Abs(offsetAlongSpanMm - holeOffsetMm) <= PreReservedMatchToleranceMm
                        && Math.Abs(centerYMm - hole.CenterYMm) <= PreReservedMatchToleranceMm)
                    {
                        return new PenetrationAssessment(
                            beam.Id,
                            PenetrationStatus.ReusePreReserved,
                            PenetrationRiskFlag.None,
                            hole.Id,
                            $"复用「{beam.Name}」已有预留套管「{hole.Name}」（Φ{hole.DiameterMm} mm，{hole.Purpose}），无需二次开孔，无新增结构风险。",
                            $"若改走梁下过梁器，完成吊顶后局部净高约为 {underBeamClearHeightMm} mm（{underBeamClearHeightMm / 1000.0:F2} m），当前直接复用预留孔更优。",
                            underBeamClearHeightMm);
                    }
                }
            }

            PenetrationRiskFlag risks = PenetrationRiskFlag.None;

            if (diameterMm <= 0
                || 2L * offsetAlongSpanMm - diameterMm < 0
                || 2L * offsetAlongSpanMm + diameterMm > 2L * beam.SpanMm
                || 2L * centerYMm - diameterMm < 2L * beam.BottomMm
                || 2L * centerYMm + diameterMm > 2L * beam.TopMm)
            {
                risks |= PenetrationRiskFlag.OutOfBeamBounds;
            }

            if (2L * offsetAlongSpanMm - diameterMm < 2L * beam.AllowedZoneStartMm
                || 2L * offsetAlongSpanMm + diameterMm > 2L * beam.AllowedZoneEndMm)
            {
                risks |= PenetrationRiskFlag.InSupportZone;
            }

            if (2L * centerYMm - diameterMm < 2L * beam.AllowedZoneBottomMm)
                risks |= PenetrationRiskFlag.HitsBottomRebar;

            if (2L * centerYMm + diameterMm > 2L * beam.AllowedZoneTopMm)
                risks |= PenetrationRiskFlag.HitsTopRebar;

            if (diameterMm > beam.MaxHoleDiameterMm)
                risks |= PenetrationRiskFlag.ExceedsMaxDiameter;

            if (diameterMm > 0)
            {
                foreach (PreReservedHole reserved in reservedHoles)
                {
                    if (ViolatesHoleSpacing(
                        beam,
                        offsetAlongSpanMm,
                        centerYMm,
                        diameterMm,
                        GetHoleOffsetAlongSpanMm(beam, reserved),
                        reserved.CenterYMm,
                        reserved.DiameterMm))
                    {
                        risks |= PenetrationRiskFlag.InsufficientHoleSpacing;
                        break;
                    }
                }
            }

            if (existingHoles != null && diameterMm > 0 && (risks & PenetrationRiskFlag.InsufficientHoleSpacing) == 0)
            {
                foreach (ExistingBeamHole existing in existingHoles)
                {
                    if (ViolatesHoleSpacing(
                        beam,
                        offsetAlongSpanMm,
                        centerYMm,
                        diameterMm,
                        existing.OffsetAlongSpanMm,
                        existing.CenterYMm,
                        existing.DiameterMm))
                    {
                        risks |= PenetrationRiskFlag.InsufficientHoleSpacing;
                        break;
                    }
                }
            }

            if (risks == PenetrationRiskFlag.None)
            {
                return new PenetrationAssessment(
                    beam.Id,
                    PenetrationStatus.CompliantWebZone,
                    PenetrationRiskFlag.None,
                    string.Empty,
                    $"「{beam.Name}」Φ{diameterMm} mm 穿孔位于跨中腹板合规区（距支座≥{beam.SupportZoneMm} mm，避开上下纵筋保护层），可规范开孔。",
                    $"如希望免开孔，也可改用梁下过梁器（吊顶后局部净高约 {underBeamClearHeightMm} mm / {underBeamClearHeightMm / 1000.0:F2} m）。",
                    underBeamClearHeightMm);
            }

            string summary = BuildRiskSummary(beam, diameterMm, risks);
            string alternativeAdvice = BuildAlternativeAdvice(beam, reservedHoles, underBeamClearHeightMm);

            return new PenetrationAssessment(
                beam.Id,
                PenetrationStatus.RiskWarning,
                risks,
                string.Empty,
                summary,
                alternativeAdvice,
                underBeamClearHeightMm);
        }

        public static PenetrationRiskDecision RecordRiskDecision(
            PenetrationAssessment assessment,
            int offsetAlongSpanMm,
            int centerYMm,
            int diameterMm,
            bool acceptRisk,
            string note = null)
        {
            if (assessment == null)
                throw new ArgumentNullException(nameof(assessment));

            return new PenetrationRiskDecision(
                assessment.BeamId,
                offsetAlongSpanMm,
                centerYMm,
                diameterMm,
                assessment.Risks,
                acceptRisk,
                note ?? string.Empty);
        }

        public static WallActionResult EvaluateWallAction(string wallId, WallAction action)
        {
            if (!ApartmentStructure.TryGetWall(wallId, out WallStructureDefinition wall))
            {
                return new WallActionResult(
                    wallId,
                    action,
                    false,
                    $"未找到墙体「{wallId}」的结构档案，默认禁止「{GetActionLabel(action)}」，请先核对结构图。");
            }

            bool allowed;
            switch (action)
            {
                case WallAction.Demolish:
                    allowed = wall.Permissions.CanDemolish;
                    break;
                case WallAction.Chase:
                    allowed = wall.Permissions.CanChase;
                    break;
                case WallAction.Drill:
                    allowed = wall.Permissions.CanDrill;
                    break;
                case WallAction.OpenDoor:
                    allowed = wall.Permissions.CanOpenDoor;
                    break;
                case WallAction.WidenOpening:
                    allowed = wall.Permissions.CanWidenOpening;
                    break;
                default:
                    return new WallActionResult(wall.WallId, action, false, "未知墙体施工动作。");
            }

            string kindLabel = ApartmentStructure.GetKindLabel(wall.Kind);
            string actionLabel = GetActionLabel(action);

            if (allowed)
            {
                string reason = wall.Kind == StructureKind.ExteriorLoadBearing && action == WallAction.Drill
                    ? $"「{wall.DisplayName}」属于{kindLabel}（{wall.Permissions.MaterialLabel}），允许必要规范{actionLabel}或复用外墙预留孔，需避开受力钢筋与外立面防水层。"
                    : $"「{wall.DisplayName}」属于{kindLabel}（{wall.Permissions.MaterialLabel}），允许执行「{actionLabel}」。";
                return new WallActionResult(wall.WallId, action, true, reason);
            }

            string denyReason = $"禁止对「{wall.DisplayName}」执行「{actionLabel}」：该墙体为{kindLabel}（{wall.Permissions.MaterialLabel}，厚 {wall.ThicknessMm} mm），{wall.Permissions.Summary}";
            return new WallActionResult(wall.WallId, action, false, denyReason);
        }

        private static string BuildRiskSummary(BeamSegment beam, int diameterMm, PenetrationRiskFlag risks)
        {
            var issues = new List<string>();
            if ((risks & PenetrationRiskFlag.OutOfBeamBounds) != 0)
                issues.Add("孔位或孔径超出梁体几何边界");
            if ((risks & PenetrationRiskFlag.InSupportZone) != 0)
                issues.Add($"侵入梁端 {beam.SupportZoneMm} mm 支座剪力区");
            if ((risks & PenetrationRiskFlag.HitsBottomRebar) != 0)
                issues.Add($"逼近或打断梁底受拉主筋区（底保护层要求≥{beam.BottomCoverMm} mm）");
            if ((risks & PenetrationRiskFlag.HitsTopRebar) != 0)
                issues.Add($"侵入梁顶负筋/保护层区（顶保护层要求≥{beam.TopCoverMm} mm）");
            if ((risks & PenetrationRiskFlag.ExceedsMaxDiameter) != 0)
                issues.Add($"孔径 Φ{diameterMm} mm 超出限值 Φ{beam.MaxHoleDiameterMm} mm");
            if ((risks & PenetrationRiskFlag.InsufficientHoleSpacing) != 0)
                issues.Add($"与相邻孔位中心距不足 {beam.MinHoleSpacingMultiplier} 倍孔径");

            return $"结构风险预警：「{beam.Name}」穿孔方案违反规范（{string.Join("；", issues)}）。继续强行开孔可能损伤主受力钢筋、引发物业叫停/加固返工风险，需玩家明确风险确认后方可记录。";
        }

        private static string BuildAlternativeAdvice(
            BeamSegment beam,
            PreReservedHole[] reservedHoles,
            int underBeamClearHeightMm)
        {
            string underBeamText = $"若改用梁下扁管过梁器或局部绕行，完成吊顶后梁下净高将降至 {underBeamClearHeightMm} mm（{underBeamClearHeightMm / 1000.0:F2} m）";
            if (reservedHoles.Length > 0)
            {
                var names = new string[reservedHoles.Length];
                for (int i = 0; i < reservedHoles.Length; i++)
                    names[i] = $"{reservedHoles[i].Name}(Φ{reservedHoles[i].DiameterMm}mm)";
                return $"建议优先复用本梁预留套管（{string.Join("、", names)}），或将孔位调整至跨中腹板合规区；{underBeamText}。";
            }

            return $"建议将孔位调整至「{beam.Name}」跨中腹板合规区（距两端≥{beam.SupportZoneMm} mm、孔径≤Φ{beam.MaxHoleDiameterMm} mm），或改走梁下；{underBeamText}。";
        }

        private static bool ViolatesHoleSpacing(
            BeamSegment beam,
            int offsetA,
            int centerYA,
            int diameterA,
            int offsetB,
            int centerYB,
            int diameterB)
        {
            long dx = offsetA - offsetB;
            long dy = centerYA - centerYB;
            long maxDiameter = Math.Max(diameterA, diameterB);
            long minSpacing = (long)beam.MinHoleSpacingMultiplier * maxDiameter;
            return dx * dx + dy * dy < minSpacing * minSpacing;
        }

        private static string GetActionLabel(WallAction action)
        {
            switch (action)
            {
                case WallAction.Demolish:
                    return "拆除";
                case WallAction.Chase:
                    return "开槽";
                case WallAction.Drill:
                    return "打孔";
                case WallAction.OpenDoor:
                    return "新开门洞";
                case WallAction.WidenOpening:
                    return "扩大门洞";
                default:
                    return action.ToString();
            }
        }
    }
}
