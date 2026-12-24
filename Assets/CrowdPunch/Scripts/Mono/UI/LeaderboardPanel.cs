using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.Platform;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static CrowdPunch.Mono.Platform.LeaderboardCatalog;
using static CrowdPunch.Mono.UI.RingsideUi;

namespace CrowdPunch.Mono.UI
{
    // Fixed slots keep focus and row positions stable when an asynchronous page arrives.
    internal sealed class LeaderboardPanel
    {
        private readonly RectTransform viewport, frame;
        private readonly CampaignLeaderboards service;
        private readonly GauntletSequence sequence;
        private readonly UnityAction confirm;
        private readonly Text heading, summary, status, pageNumber, scoreTitle, detailTitle;
        private readonly Text[,] cells = new Text[11, 4];
        private readonly Image[] stripes = new Image[11];
        private readonly Button play, previous, next;
        private readonly Button[] categories = new Button[3], views = new Button[3];
        private readonly int[] columns = { 34, 196, 625, 866, 1112 };
        private int board, index, page;
        private BoardView view;
        private BoardView? preference;
        private bool choosing;
        private double updateAt;
        private int drawnRevision = -1;

        internal Button First => categories[Category];
        internal BoardView? Preference => preference;
        private int Category => board == Campaign ? 0 : board == Biggest ? 2 : 1;

        internal LeaderboardPanel(RectTransform viewport, GauntletSequence sequence, int selected,
            UnityAction back, UnityAction confirm, BoardView? preference)
        {
            this.viewport = viewport;
            this.sequence = sequence;
            this.confirm = confirm;
            this.preference = preference;
            service = PlatformSession.Current?.Leaderboards;
            index = selected < 0 ? Mathf.Clamp(sequence.NextUnfinished, 0, sequence.LevelCount - 1) : selected;
            frame = (RectTransform)PauseMenu.CreateUiObject("Rankings", viewport).transform;
            frame.anchorMin = frame.anchorMax = frame.pivot = Vector2.one * .5f;
            frame.sizeDelta = new Vector2(1140, 736);
            frame.anchoredPosition = Vector2.zero;
            Block("Banner", 20, 12, 1100, 66, new Color32(38, 55, 127, 255));
            Block("Trim", 20, 12, 9, 66, Red);
            Caption("Leaderboards", 42, 14, 549, 58, 42, Paper);
            summary = Caption("", 598, 14, 500, 58, 24, Gold, true);
            categories[0] = ActionAt("CAMPAIGN", 20, 88, 352, () => Switch(Campaign));
            categories[1] = ActionAt("LEVEL", 382, 88, 352, () => Switch(Level()));
            categories[2] = ActionAt("Biggest Punch", 744, 88, 376, () => Switch(Biggest));
            previous = ActionAt("<", 20, 148, 72, () => Step(-1));
            heading = Caption("", 102, 148, 416, 48, 23, Sky);
            next = ActionAt(">", 522, 148, 72, () => Step(1));
            views[0] = ActionAt("Global", 610, 148, 156, () => Select(BoardView.Global));
            views[1] = ActionAt("Around Me", 776, 148, 174, () => Select(BoardView.Nearby));
            views[2] = ActionAt("Friends", 960, 148, 160, () => Select(BoardView.Friends));
            Block("Table header", 20, 209, 1100, 35, new Color32(51, 65, 138, 255));
            Header(0, "#");
            Header(1, "Steam");
            scoreTitle = Header(2, "");
            detailTitle = Header(3, "");
            for (int r = 0; r < stripes.Length; r++)
            {
                int y = 244 + r * 33;
                stripes[r] = Block("Standing", 20, y, 1100, 33, Ink);
                for (int c = 0; c < 4; c++)
                    cells[r, c] = Caption("", columns[c], y, columns[c + 1] - columns[c] - 16, 33, 22, Paper, c >= 2);
            }
            status = Caption("", 34, 610, 1072, 45, 22, ScoreCyan);
            ActionAt("Back", 20, 666, 247, back);
            ActionAt("<<", 297, 666, 96, () => Move(-1));
            pageNumber = Caption("", 405, 666, 106, 48, 22, Paper);
            pageNumber.alignment = TextAnchor.MiddleCenter;
            ActionAt(">>", 525, 666, 96, () => Move(1));
            play = ActionAt("Play", 773, 666, 347, () => sequence.SelectLevel(index));
            Switch(selected < 0 ? Campaign : Level());
        }

        private int Level() => Number(sequence.Campaign.Get(index).id);

        private void Step(int delta)
        {
            index = (index + delta + sequence.LevelCount) % sequence.LevelCount;
            Switch(Level());
        }

        private void Switch(int id)
        {
            board = id;
            view = preference ?? BoardView.Friends;
            choosing = !preference.HasValue;
            page = 0;
            bool level = IsLevel(board);
            previous.gameObject.SetActive(level);
            next.gameObject.SetActive(level);
            play.gameObject.SetActive(level && sequence.CanSelect(index));
            heading.text = level ? GameText.CampaignLevelTag(sequence.Campaign, index)
                : GameText.Get(board == Campaign ? "CAMPAIGN" : "Biggest Punch");
            scoreTitle.text = GameText.Get(board == Biggest ? "DEFEATED" : "SCORE");
            detailTitle.text = GameText.Get(level ? "PUNCHES" : "LEVEL");
            updateAt = 0;
            Tick();
        }

        private void Select(BoardView target)
        {
            preference = view = target;
            choosing = false;
            page = 0;
            updateAt = 0;
            Tick();
        }

        private bool hasNext;
        private void Move(int delta)
        {
            if (page + delta < 0 || delta > 0 && !hasNext) return;
            page += delta;
            updateAt = 0;
            Tick();
        }

        internal void Tick()
        {
            var size = viewport.rect.size;
            frame.localScale = Vector3.one * Mathf.Min(size.x / 1140, size.y / 736) * .98f;
            if (Time.unscaledTimeAsDouble < updateAt) return;
            bool redraw = updateAt == 0;
            updateAt = Time.unscaledTimeAsDouble + .25;
            if (choosing && service != null)
            {
                var friends = service.Page(board, BoardView.Friends);
                if (friends != null)
                {
                    if (System.Array.Exists(friends, row => !row.Mine)) choosing = false;
                    else if (service.Page(board, BoardView.Personal) is { } own)
                    {
                        view = own.Length == 0 ? BoardView.Global : BoardView.Nearby;
                        choosing = false;
                    }
                    else view = BoardView.Friends;
                }
            }

            if (!choosing) service?.Page(board, BoardView.Personal);
            var rows = service?.Page(board, view, view == BoardView.Global ? page / 2 : 0);
            int revision = service?.Revision ?? 0;
            if (!redraw && drawnRevision == revision) return;
            drawnRevision = revision;
            for (int i = 0; i < 3; i++)
            {
                categories[i].transform.localScale = i == Category ? Vector3.one : Vector3.one * .91f;
                views[i].transform.localScale = i == (int)view ? Vector3.one : Vector3.one * .9f;
            }
            int start = view == BoardView.Global ? page % 2 * 10 : page * 10;
            int length = rows?.Length ?? 0;
            hasNext = view != BoardView.Nearby && (length > start + 10 || view == BoardView.Global && length == 20);
            pageNumber.text = (page + 1).ToString();
            for (int r = 0; r < stripes.Length; r++)
            {
                bool show = r + start < length && (r < 10 || view == BoardView.Nearby);
                stripes[r].color = r % 2 == 0 ? new Color32(27, 38, 91, 255) : Ink;
                for (int c = 0; c < 4; c++) cells[r, c].text = "";
                if (!show) continue;
                var row = rows[start + r];
                var score = row.Score;
                if (row.Mine) stripes[r].color = Gold;
                for (int c = 0; c < 4; c++) cells[r, c].color = row.Mine ? Ink : Paper;
                cells[r, 0].text = view == BoardView.Friends ? $"#{start + r + 1}  /  #{row.Rank}" : $"#{row.Rank}";
                cells[r, 1].text = DisplayName(row.Name);
                if (score.Key < 0 || IsLevel(board) && score.Points > MaxPoints) continue;
                cells[r, 2].text = (IsLevel(board) ? score.Points : score.Key).ToString("N0", GameText.FormatProvider);
                cells[r, 3].text = IsLevel(board) ? score.Punches.ToString()
                    : !score.Valid(board) ? "-" : board == Campaign ? $"{score.Details[1]} / 81"
                    : SourceTag(score.Details[1]);
            }
            summary.text = RankText(service, board);
            status.text = service == null || service.Unavailable(board) ? GameText.Get("Unavailable")
                : !service.Online ? GameText.Get("Offline")
                : rows == null ? GameText.Get("Loading\u2026")
                : length <= start ? GameText.Get(view == BoardView.Friends ? "No friends ranked" : "No entries")
                : view == BoardView.Friends ? GameText.Get("Friends") + " #   /   " + GameText.Get("Global") + " #" : "";
            if (service != null && board == Campaign && service.Projected is { } total
                && total.Key > (service.Best(Campaign)?.Key ?? -1))
                status.text += "   " + GameText.Get("Pending") + "  " + GameText.Format("{0} pts", total.Key);
        }

        private string SourceTag(int id)
        {
            for (int i = 0; i < sequence.LevelCount; i++)
                if (Number(sequence.Campaign.Get(i).id) == id)
                    return GameText.CampaignLevelTag(sequence.Campaign, i);
            return "-";
        }

        private static string DisplayName(string name)
        {
            string clean = (name ?? "?").Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' ');
            if (clean.Length <= 30) return clean;
            return clean.Substring(0, char.IsHighSurrogate(clean[28]) ? 28 : 29) + "...";
        }

        internal static string ResultText(CampaignLeaderboards boards, int id)
        {
            string status = RankText(boards, id);
            if (boards == null || !boards.Online || boards.Pending(id) || boards.Unavailable(id)) return status;
            if (boards.Page(id, BoardView.Personal) == null) return GameText.Get("Loading\u2026");
            var friends = boards.Page(id, BoardView.Friends);
            if (friends == null || friends.Length < 2) return status;
            int mine = System.Array.FindIndex(friends, row => row.Mine);
            if (mine < 0) return status;
            status += "   /   " + GameText.Get("Friends") + " #" + (mine + 1);
            if (mine > 0 && IsLevel(id))
            {
                var ahead = friends[mine - 1].Score;
                var own = friends[mine].Score;
                if (ahead.Valid(id) && own.Valid(id) && ahead.Key > own.Key)
                    status += ahead.Points == own.Points
                        ? "   (-" + (own.Punches - ahead.Punches) + " " + GameText.Get("PUNCHES") + ")"
                        : "   (+" + GameText.Format("{0} pts", ahead.Points - own.Points) + ")";
            }
            return status;
        }

        internal static string RankText(CampaignLeaderboards boards, int id)
        {
            if (boards == null || id < 0 || boards.Unavailable(id)) return GameText.Get("Unavailable");
            if (boards.Unsaved) return GameText.Get("SAVE PENDING");
            if (boards.Pending(id)) return GameText.Get("Pending");
            int rank = boards.Rank(id);
            if (rank == 0) return GameText.Get(!boards.Online ? "Offline" : "Unranked");
            int gain = boards.Movement(id);
            return GameText.Get(boards.Online ? "Global" : "Offline") + "  #" + rank + (gain > 0 ? "  (+" + gain + ")" : "");
        }

        private Text Header(int c, string label) =>
            Caption(label, columns[c], 209, columns[c + 1] - columns[c] - 16, 35, 18, Sky, c >= 2);

        private Text Caption(string label, float x, float y, float w, float h, int font, Color color, bool right = false)
        {
            var t = Label(frame, label, font, h, color);
            Position(t.rectTransform, x, y, w, h);
            t.supportRichText = false;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.Min(14, font);
            t.resizeTextMaxSize = font;
            t.alignment = right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            return t;
        }

        private Image Block(string name, float x, float y, float w, float h, Color color)
        {
            var block = RingsideUi.Image(frame, name, color);
            Position(block.rectTransform, x, y, w, h);
            return block;
        }

        private Button ActionAt(string label, float x, float y, float w, UnityAction activate)
        {
            var b = Action(frame, label, () => { confirm(); activate(); }, true, false, 48, 23);
            Position((RectTransform)b.transform, x, y, w, 48);
            return b;
        }

        private static void Position(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
        }
    }
}
