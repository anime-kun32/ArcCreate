using ArcCreate.Gameplay.Data;
using ArcCreate.Utility;
using UnityEngine;

namespace ArcCreate.Gameplay.Judgement.Input
{
    // D F J K: lanes 1-4 (S, L: extra lanes), plus sky notes on their side. C M: any sky note. W E: blue arc. O P: red arc.
    public class KeyboardInputHandler : IInputHandler
    {
        private const int DirectionLeniencyMs = 100;
        private const int DirectionSampleMs = 25;
        private const float CentreThreshold = 0.02f; // fraction of screen width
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
            // Like on Switch, lane keys also hit sky notes on their side of the screen
            for (int lane = 0; lane < LaneKeys.Length; lane++)
            {
                if (UnityEngine.Input.GetKeyDown(LaneKeys[lane]))
                {
                    int side = lane < LaneKeys.Length / 2 ? -1 : 1;
                    HitEarliest(currentTiming, lane, side, laneTapRequests, arcTapRequests);
                }
            }

            // Extra sky keys hit either side
            foreach (KeyCode key in SkyKeys)
            {
                if (UnityEngine.Input.GetKeyDown(key))
                {
                    HitEarliest(currentTiming, -1, 0, laneTapRequests, arcTapRequests);
                }
            }
        }

        // One key press hits one note: the earliest floor note in its lane or sky note on its side
        private void HitEarliest(
            int currentTiming,
            int lane,
            int side,
            UnorderedList<LaneTapJudgementRequest> laneTapRequests,
            UnorderedList<ArcTapJudgementRequest> arcTapRequests)
        {
            int floor = -1;
            for (int i = laneTapRequests.Count - 1; i >= 0; i--)
            {
                if (lane >= 0
                 && Mathf.Abs(laneTapRequests[i].Lane - lane) < 0.5f
                 && (floor < 0 || laneTapRequests[i].AutoAtTiming < laneTapRequests[floor].AutoAtTiming))
                {
                    floor = i;
                }
            }

            int sky = -1;
            for (int i = arcTapRequests.Count - 1; i >= 0; i--)
            {
                if (IsOnSide(arcTapRequests[i], side)
                 && (sky < 0 || arcTapRequests[i].AutoAtTiming < arcTapRequests[sky].AutoAtTiming))
                {
                    sky = i;
                }
            }

            if (sky >= 0 && (floor < 0 || arcTapRequests[sky].AutoAtTiming <= laneTapRequests[floor].AutoAtTiming))
            {
                var req = arcTapRequests[sky];
                req.Receiver.ProcessArcTapJudgement(currentTiming - req.AutoAtTiming, req.Properties);
                arcTapRequests.RemoveAt(sky);
            }
            else if (floor >= 0)
            {
                var req = laneTapRequests[floor];
                req.Receiver.ProcessLaneTapJudgement(currentTiming - req.AutoAtTiming, req.Properties);
                laneTapRequests.RemoveAt(floor);
            }
        }

        // side: -1 left, 1 right, 0 any. Notes in the middle count as both.
        private bool IsOnSide(ArcTapJudgementRequest req, int side)
        {
            if (side == 0)
            {
                return true;
            }

            var camera = Services.Camera.GameplayCamera;
            Vector3 offset = req.Properties.CurrentJudgementOffset;
            float note = camera.WorldToScreenPoint(new Vector3(req.X, req.Y, 0) + offset).x;
            float middle = camera.WorldToScreenPoint(new Vector3(0, req.Y, 0) + offset).x;
            float delta = note - middle;

            return Mathf.Abs(delta) <= Screen.width * CentreThreshold || (delta > 0 ? 1 : -1) == side;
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
