using UnityEngine;

namespace NonsensicalKit.ScriptAnimation
{
    /// <summary>
    /// 堆垛机取/放货：机身停在当前货位，一级/二级货叉沿各自本地伸缩轴做「伸/缩」，
    /// 升降轴（LiftAxis）沿升降方向做「抬升/放下」（相对货位高度的增量）。
    ///
    /// 时序（升降轴与货叉伸缩轴交错，取/放货顺序不同）：
    ///   取货 PickUp：
    ///     ① 伸叉：行驶位 → 插入/放货位（升降保持货位高度）
    ///     ② [停顿切货]（货叉在插入位，升降在货位高度）
    ///     ③ 抬升：货位高度 → 货位高度 + 抬起量（货叉仍在插入位）
    ///     ④ 收叉：插入位 → 行驶位（升降保持抬起高度）
    ///     ⑤ 降下：抬起高度 → 货位高度（货叉已回行驶位）
    ///   放货 PutDown：
    ///     ① 抬起：货位高度 → 货位高度 + 抬起量（货叉保持行驶位）
    ///     ② 伸叉：行驶位 → 插入/放货位（升降保持抬起高度）
    ///     ③ 降下：抬起高度 → 货位高度（货叉仍在插入位，把货物落到货位上）
    ///     ④ [停顿切货]（货叉在插入位，升降已回货位高度）
    ///     ⑤ 收叉：插入位 → 行驶位（升降保持货位高度）
    ///
    /// 货位高度基准在 Clip 开场锁存一次（Mixer 在钉好前序 StackerClip 终点 / Home 之后取），
    /// 之后整段不再读取活的升降轴位置，避免没有前序时抬升量被逐帧叠加。
    /// </summary>
    public static class StackerForkSampler
    {
        /// <summary>统一的五段相位时间轴。取/放货各段的含义随 Mode 不同（见类注释）。</summary>
        private struct PhaseTimes
        {
            /// <summary>第一段（取货=伸叉；放货=抬起）。</summary>
            public float S1;

            /// <summary>第二段（取货=停顿切货；放货=伸叉）。</summary>
            public float S2;

            /// <summary>第三段（取货=抬升；放货=降下）。</summary>
            public float S3;

            /// <summary>第四段（取货=收叉；放货=停顿切货）。</summary>
            public float S4;

            /// <summary>第五段（取货=降下；放货=收叉）。</summary>
            public float S5;

            public float Total => S1 + S2 + S3 + S4 + S5;
        }

        public static float EstimateDuration(
            StackerAnim anim, StackerForkClipData data, float frameRate = 60f)
        {
            if (anim == null || data == null)
                return -1f;

            float total = BuildPhases(anim, data, frameRate).Total;
            return total > 1e-6f ? total : 0.01f;
        }

        /// <summary>货叉伸缩位与抬起量都无变化（或没绑定货叉）：货叉与升降轴都不动。</summary>
        public static bool IsDegenerate(StackerAnim anim, StackerForkClipData data)
        {
            if (anim == null || data == null)
                return false;
            if (anim.PrimaryFork == null && anim.SecondaryFork == null)
                return true;

            bool forkStatic = true;
            if (anim.PrimaryFork != null &&
                Mathf.Abs(data.ForkPlaceOffset - data.ForkTravelOffset) > 1e-4f)
                forkStatic = false;
            if (anim.SecondaryFork != null &&
                Mathf.Abs(data.SecondaryForkPlaceOffset - data.SecondaryForkTravelOffset) > 1e-4f)
                forkStatic = false;

            // 升降轴：只要抬起量非零，升降轴就有动作。
            if (Mathf.Abs(data.LiftOffset) > 1e-4f)
                return false;

            return forkStatic;
        }

        /// <summary>货物切换停顿落在 Clip 本地时间轴上的位置，供 CargoSwapMarker 使用。</summary>
        public static bool TryGetCargoSwapWindow(
            StackerAnim anim, StackerForkClipData data, float frameRate, out CargoSwapWindow window)
        {
            window = default;
            if (anim == null || data == null || (anim.PrimaryFork == null && anim.SecondaryFork == null))
                return false;

            PhaseTimes phases = BuildPhases(anim, data, frameRate);
            bool pickUp = data.Mode == ForkliftMode.PickUp;

            // 停顿段：取货在 S2（伸叉到位后）；放货在 S4（降回货位高度后、收叉前）。
            float localStart = pickUp ? phases.S1 : phases.S1 + phases.S2 + phases.S3;
            float duration = pickUp ? phases.S2 : phases.S4;

            window = new CargoSwapWindow
            {
                LocalStart = localStart,
                Duration = duration,
                ContentDuration = phases.Total
            };
            return window.IsValid;
        }

        public static void Sample(
            StackerAnim anim, StackerForkClipData data, float normalizedTime, float frameRate = 60f)
        {
            if (anim == null || data == null)
                return;

            Sample(anim, data, normalizedTime, anim.CurrentLiftHeight, frameRate);
        }

        /// <summary>
        /// 用外部锁存的货位高度基准采样。Mixer 在 Clip 开场取一次，
        /// 避免每帧读活的升降轴位置导致抬升量被逐帧叠加。
        /// </summary>
        public static void Sample(
            StackerAnim anim,
            StackerForkClipData data,
            float normalizedTime,
            float slotHeight,
            float frameRate)
        {
            if (anim == null || data == null)
                return;

            PhaseTimes phases = BuildPhases(anim, data, frameRate);
            float elapsed = Mathf.Clamp01(normalizedTime) * Mathf.Max(0.01f, phases.Total);

            bool pickUp = data.Mode == ForkliftMode.PickUp;

            // 货位高度基准由调用方给（Clip 开场锁存），不随动作漂移。
            float liftAmount = data.LiftOffset;

            // 货叉伸缩。
            if (anim.PrimaryFork != null)
            {
                float fork = EvaluateFork(elapsed, phases, pickUp,
                    data.ForkTravelOffset, data.ForkPlaceOffset);
                SetForkOffset(anim.PrimaryFork, anim.PrimaryForkAxisLocal, fork);
            }

            if (anim.SecondaryFork != null)
            {
                float fork = EvaluateFork(elapsed, phases, pickUp,
                    data.SecondaryForkTravelOffset, data.SecondaryForkPlaceOffset);
                SetForkOffset(anim.SecondaryFork, anim.SecondaryForkAxisLocal, fork);
            }

            // 升降轴：抬升/放下。
            anim.ApplyLiftHeight(EvaluateLift(elapsed, phases, pickUp, slotHeight, liftAmount));
        }

        /// <summary>
        /// 货叉伸缩位置：
        ///   取货：S1 伸叉，S2 停顿(插入位)，S3 抬升(插入位不动)，S4 收叉，S5 降下(已回行驶位)。
        ///   放货：S1 抬起(行驶位不动)，S2 伸叉，S3 降下(插入位不动)，S4 停顿(插入位)，S5 收叉。
        /// </summary>
        private static float EvaluateFork(
            float elapsed, PhaseTimes phases, bool pickUp, float travel, float place)
        {
            if (pickUp)
            {
                // 取货：伸叉(S1) → 停插入位(S2+S3) → 收叉(S4) → 停行驶位(S5)
                if (elapsed <= phases.S1)
                    return Mathf.Lerp(travel, place, Ratio(elapsed, phases.S1));
                if (elapsed <= phases.S1 + phases.S2 + phases.S3)
                    return place;
                if (elapsed <= phases.S1 + phases.S2 + phases.S3 + phases.S4)
                    return Mathf.Lerp(place, travel,
                        Ratio(elapsed - phases.S1 - phases.S2 - phases.S3, phases.S4));
                return travel;
            }
            else
            {
                // 放货：停行驶位(S1) → 伸叉(S2) → 停插入位(S3+S4) → 收叉(S5)
                if (elapsed <= phases.S1)
                    return travel;
                if (elapsed <= phases.S1 + phases.S2)
                    return Mathf.Lerp(travel, place,
                        Ratio(elapsed - phases.S1, phases.S2));
                if (elapsed <= phases.S1 + phases.S2 + phases.S3 + phases.S4)
                    return place;
                return Mathf.Lerp(place, travel,
                    Ratio(elapsed - phases.S1 - phases.S2 - phases.S3 - phases.S4, phases.S5));
            }
        }

        /// <summary>
        /// 升降轴高度：
        ///   取货：S1+S2 货位高度，S3 抬升，S4 保持抬起高度，S5 降回货位高度。
        ///   放货：S1 抬起，S2 保持抬起高度，S3 降回货位高度，S4+S5 保持货位高度。
        /// </summary>
        private static float EvaluateLift(
            float elapsed, PhaseTimes phases, bool pickUp, float slotHeight, float liftAmount)
        {
            float liftTarget = slotHeight + liftAmount;

            if (pickUp)
            {
                if (elapsed <= phases.S1 + phases.S2)
                    return slotHeight;
                if (elapsed <= phases.S1 + phases.S2 + phases.S3)
                    return Mathf.Lerp(slotHeight, liftTarget,
                        Ratio(elapsed - phases.S1 - phases.S2, phases.S3));
                if (elapsed <= phases.S1 + phases.S2 + phases.S3 + phases.S4)
                    return liftTarget;
                return Mathf.Lerp(liftTarget, slotHeight,
                    Ratio(elapsed - phases.S1 - phases.S2 - phases.S3 - phases.S4, phases.S5));
            }
            else
            {
                // 放货：S1 抬起 → S2 保持抬起高度 → S3 降回货位高度（货叉仍在插入位）→ S4 停顿 → S5 保持
                if (elapsed <= phases.S1)
                    return Mathf.Lerp(slotHeight, liftTarget, Ratio(elapsed, phases.S1));
                if (elapsed <= phases.S1 + phases.S2)
                    return liftTarget;
                if (elapsed <= phases.S1 + phases.S2 + phases.S3)
                    return Mathf.Lerp(liftTarget, slotHeight,
                        Ratio(elapsed - phases.S1 - phases.S2, phases.S3));
                return slotHeight;
            }
        }

        private static PhaseTimes BuildPhases(StackerAnim anim, StackerForkClipData data, float frameRate)
        {
            bool pickUp = data.Mode == ForkliftMode.PickUp;

            // 伸缩时长（伸与收等距离、同速度，故等时长）。
            float extendTime = 0f;
            float retractTime = 0f;
            float extendDist = 0f;
            float retractDist = 0f;

            if (anim.PrimaryFork != null)
            {
                float d = Mathf.Abs(data.ForkPlaceOffset - data.ForkTravelOffset);
                float t = DurationUtility.TimeForDistance(
                    d, DurationUtility.SafeSpeed(data.ForkSpeed));
                extendTime = Mathf.Max(extendTime, t);
                retractTime = Mathf.Max(retractTime, t);
                extendDist = Mathf.Max(extendDist, d);
                retractDist = Mathf.Max(retractDist, d);
            }

            if (anim.SecondaryFork != null)
            {
                float d = Mathf.Abs(data.SecondaryForkPlaceOffset - data.SecondaryForkTravelOffset);
                float t = DurationUtility.TimeForDistance(
                    d, DurationUtility.SafeSpeed(data.SecondaryForkSpeed));
                extendTime = Mathf.Max(extendTime, t);
                retractTime = Mathf.Max(retractTime, t);
                extendDist = Mathf.Max(extendDist, d);
                retractDist = Mathf.Max(retractDist, d);
            }

            // 升降时长（抬升与降下等距离、同速度，故等时长）。
            float liftTime = 0f;
            float liftAmount = Mathf.Abs(data.LiftOffset);
            if (liftAmount > 1e-4f)
            {
                liftTime = DurationUtility.TimeForDistance(
                    liftAmount, DurationUtility.SafeSpeed(anim.LiftSpeed));
            }

            float hold = DurationUtility.TimeForFrames(data.ResolveCargoSwapHoldFrames(), frameRate);

            if (extendDist <= 1e-4f && retractDist <= 1e-4f && liftAmount <= 1e-4f)
            {
                // 货叉与升降轴都不动：整段只留一段可见占位时长。
                // 停顿段要落在各自的停顿相位上（取货 S2 / 放货 S4），否则放货取不到货物切换窗口。
                float idle = Mathf.Max(DurationUtility.DegeneratePathHoldDuration, hold);
                return pickUp
                    ? new PhaseTimes { S1 = 0f, S2 = idle, S3 = 0f, S4 = 0f, S5 = 0f }
                    : new PhaseTimes { S1 = 0f, S2 = 0f, S3 = 0f, S4 = idle, S5 = 0f };
            }

            // 取货：S1=伸叉 S2=停顿 S3=抬升 S4=收叉 S5=降下
            // 放货：S1=抬起 S2=伸叉 S3=降下 S4=停顿 S5=收叉
            if (pickUp)
            {
                return new PhaseTimes
                {
                    S1 = extendTime,
                    S2 = hold,
                    S3 = liftTime,
                    S4 = retractTime,
                    S5 = liftTime
                };
            }
            else
            {
                return new PhaseTimes
                {
                    S1 = liftTime,
                    S2 = extendTime,
                    S3 = liftTime,
                    S4 = hold,
                    S5 = retractTime
                };
            }
        }

        private static float Ratio(float elapsed, float duration)
            => duration > 1e-5f ? Mathf.Clamp01(elapsed / duration) : 1f;

        private static void SetForkOffset(Transform fork, Vector3 axisLocal, float offset)
        {
            if (fork == null)
                return;

            Vector3 axis = axisLocal.sqrMagnitude > 1e-6f ? axisLocal.normalized : Vector3.forward;
            Vector3 local = fork.localPosition;
            local -= axis * Vector3.Dot(local, axis);
            local += axis * offset;
            fork.localPosition = local;
        }
    }
}
