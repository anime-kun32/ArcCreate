using ArcCreate.Gameplay.Data;
using ArcCreate.Utility;
using UnityEngine;

namespace ArcCreate.Gameplay.Judgement.Input
{
    // D F J K: lanes 1-4 (S, L: extra lanes). C M: sky notes. W E: blue arc. O P: red arc.
    public class KeyboardInputHandler : IInputHandler
    {
        private const int DirectionLeniencyMs = 100;
        private const int DirectionSampleMs = 25;
        private const float FlatThreshold = 0.002f; // fraction of screen width

        private static readonly KeyCode[] LaneKeys = { KeyCode.S, KeyCode.D, KeyCode.F, KeyCode.J, KeyCode.K, KeyCode.L };
        private static readonly KeyCode[] SkyKeys = { KeyCode.C, KeyCode.M };
        private static readonly KeyCode[] ArcLeft = { KeyCode.W, KeyCode.O };
        private static readonly KeyCode[] ArcRight = { KeyCode.E, KeyCode.P };

        // Per arc color: -1 left, 1 right, 0 nothing held. Newest key wins.
        private readonly int[] direction = new int[2];

        public void PollInput()
        {
            for (int lane = 0; lane < LaneKeys.Length; lane++)
            {
                if (UnityEngine.Input.GetKey(LaneKeys[lane]))
                {
                    Services.InputFeedback.LaneFeedback(lane);
                }
            }

            for (int color = 0; color < direction.Length; color++)
            {
                bool left = UnityEngine.Input.GetKey(ArcLeft[color]);
                bool right = UnityEngine.Input.GetKey(ArcRight[color]);

                if (UnityEngine.Input.GetKeyDown(ArcLeft[color]))
                {
                    direction[color] = -1;
                }

                if (UnityEngine.Input.GetKeyDown(ArcRight[color]))
                {
                    direction[color] = 1;
                }

                if (!left && !right)
                {
                    direction[color] = 0;
                }
                else if ((direction[color] == -1 && !left) || (direction[color] != -1 && !right))
                {
                    direction[color] = left ? -1 : 1;
                }
            }
        }

        public void HandleTapRequests(
            int currentTiming,
            UnorderedList<LaneTapJudgementRequest> laneTapRequests,
            UnorderedList<ArcTapJudgementRequest> arcTapRequests)
        {
            for (int lane = 0; lane < LaneKeys.Length; lane++)
            {
                if (!UnityEngine.Input.GetKeyDown(LaneKeys[lane]))
                {
                    continue;
                }

                int best = -1;
                for (int i = laneTapRequests.Count - 1; i >= 0; i--)
                {
                    if (Mathf.Abs(laneTapRequests[i].Lane - lane) < 0.5f
                     && (best < 0 || laneTapRequests[i].AutoAtTiming < laneTapRequests[best].AutoAtTiming))
                    {
                        best = i;
                    }
                }

                if (best >= 0)
                {
                    var req = laneTapRequests[best];
                    req.Receiver.ProcessLaneTapJudgement(currentTiming - req.AutoAtTiming, req.Properties);
                    laneTapRequests.RemoveAt(best);
                }
            }

            // Either sky key hits the earliest sky note. Doubles need both.
            foreach (KeyCode key in SkyKeys)
            {
                if (!UnityEngine.Input.GetKeyDown(key))
                {
                    continue;
                }

                int best = -1;
                for (int i = arcTapRequests.Count - 1; i >= 0; i--)
                {
                    if (best < 0 || arcTapRequests[i].AutoAtTiming < arcTapRequests[best].AutoAtTiming)
                    {
                        best = i;
                    }
                }

                if (best >= 0)
                {
                    var req = arcTapRequests[best];
                    req.Receiver.ProcessArcTapJudgement(currentTiming - req.AutoAtTiming, req.Properties);
                    arcTapRequests.RemoveAt(best);
                }
            }
        }

        public void HandleLaneHoldRequests(int currentTiming, UnorderedList<LaneHoldJudgementRequest> requests)
        {
            for (int i = requests.Count - 1; i >= 0; i--)
            {
                var req = requests[i];
                if (currentTiming < req.StartAtTiming || req.Receiver.IsLocked)
                {
                    continue;
                }

                int lane = Mathf.RoundToInt(req.Lane);
                if (lane >= 0 && lane < LaneKeys.Length && UnityEngine.Input.GetKey(LaneKeys[lane]))
                {
                    req.Receiver.ProcessLaneHoldJudgement(currentTiming >= req.ExpireAtTiming, req.IsJudgement, req.Properties);
                    requests.RemoveAt(i);
                }
            }
        }

        public void HandleArcRequests(int currentTiming, UnorderedList<ArcJudgementRequest> requests)
        {
            for (int i = requests.Count - 1; i >= 0; i--)
            {
                var req = requests[i];
                if (currentTiming < req.StartAtTiming || !IsFollowing(req.Arc, currentTiming))
                {
                    continue;
                }

                req.Receiver.ProcessArcJudgement(currentTiming >= req.ExpireAtTiming, req.IsJudgement, req.Properties);
                requests.RemoveAt(i);
            }
        }

        public void ResetJudge()
        {
            direction[0] = 0;
            direction[1] = 0;
            ArcColorLogic.ResetAll();
        }

        private bool IsFollowing(Arc arc, int timing)
        {
            // Extra arc colors accept either hand
            if (arc.Color < 0 || arc.Color >= direction.Length)
            {
                return direction[0] != 0 || direction[1] != 0;
            }

            int held = direction[arc.Color];
            if (held == 0)
            {
                return false;
            }

            for (int offset = -DirectionLeniencyMs; offset <= DirectionLeniencyMs; offset += DirectionLeniencyMs)
            {
                int wanted = DirectionAt(arc, timing + offset);
                if (wanted == 0 || wanted == held)
                {
                    return true;
                }
            }

            return false;
        }

        private int DirectionAt(Arc arc, int timing)
        {
            int from = Mathf.Clamp(timing - DirectionSampleMs, arc.Timing, arc.EndTiming);
            int to = Mathf.Clamp(timing + DirectionSampleMs, arc.Timing, arc.EndTiming);
            float delta = ScreenX(arc, to) - ScreenX(arc, from);

            if (Mathf.Abs(delta) <= Screen.width * FlatThreshold)
            {
                return 0;
            }

            return delta > 0 ? 1 : -1;
        }

        private float ScreenX(Arc arc, int timing)
        {
            var world = new Vector3(arc.WorldSegmentedXAt(timing), arc.WorldSegmentedYAt(timing), 0);
            return Services.Camera.GameplayCamera.WorldToScreenPoint(world).x;
        }
    }
}
