using System;
using System.Collections.Generic;

namespace MothUI.Storage
{
    public static class StashPlan
    {
        public enum Fresh { None, Matching, Any }

        public struct Slot
        {
            public int Type, Count, Max;
            public long Kind;
            public bool Locked;
            public bool Empty => Type == 0 || Count <= 0;
        }

        public struct Move
        {
            public int From, To, Count;
            public bool Fresh;
        }

        public static List<Move> Into(Slot[] bag, Slot[] box, Fresh fresh)
        {
            var moves = new List<Move>();
            for (int i = 0; i < bag.Length; i++)
            {
                if (bag[i].Locked || bag[i].Empty) continue;
                for (int j = 0; j < box.Length && bag[i].Count > 0; j++)
                {
                    if (box[j].Empty || box[j].Kind != bag[i].Kind) continue;
                    int n = Math.Min(box[j].Max - box[j].Count, bag[i].Count);
                    if (n <= 0) continue;
                    box[j].Count += n;
                    bag[i].Count -= n;
                    moves.Add(new Move { From = i, To = j, Count = n });
                }
                if (bag[i].Count <= 0 || fresh == Fresh.None || (fresh == Fresh.Matching && !Holds(box, bag[i].Type))) continue;
                for (int j = 0; j < box.Length; j++)
                {
                    if (!box[j].Empty) continue;
                    box[j] = bag[i];
                    box[j].Locked = false;
                    moves.Add(new Move { From = i, To = j, Count = bag[i].Count, Fresh = true });
                    bag[i].Count = 0;
                    break;
                }
            }
            return moves;
        }

        public static List<Move> TopUp(Slot[] mine, Slot[] box)
        {
            var moves = new List<Move>();
            for (int i = 0; i < mine.Length; i++)
            {
                if (mine[i].Empty) continue;
                for (int j = 0; j < box.Length && mine[i].Count < mine[i].Max; j++)
                {
                    if (box[j].Empty || box[j].Kind != mine[i].Kind) continue;
                    int n = Math.Min(mine[i].Max - mine[i].Count, box[j].Count);
                    if (n <= 0) continue;
                    mine[i].Count += n;
                    box[j].Count -= n;
                    moves.Add(new Move { From = j, To = i, Count = n });
                }
            }
            return moves;
        }

        static bool Holds(Slot[] box, int type)
        {
            foreach (Slot s in box)
                if (!s.Empty && s.Type == type) return true;
            return false;
        }
    }
}
