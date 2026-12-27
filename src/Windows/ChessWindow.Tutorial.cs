using System;
using System.Drawing;

namespace ClassicChess
{
    internal sealed partial class ChessWindow
    {

        private void AdvanceTutorial(bool skip)
        {
            if (!playingRun || run == null) return;
            int lesson = RogueTutorial.Current(run);
            if (lesson == 0) return;
            run.TutorialLesson = skip ? RogueTutorial.Completed : lesson + 1;
            PersistGame();
            RefreshTutorial();
        }

        private void RefreshTutorial()
        {
            int lesson = playingRun && run != null ? RogueTutorial.Current(run) : 0;
            if (lesson == 0)
            {
                bool wasVisible = tutorial.Visible;
                tutorial.Hide();
                shopView.ShowTutorial(null);
                tutorialArrow.Hide();
                if (wasVisible) LayoutPiecePreview();
                return;
            }

            Control target = null;
            string text;
            int square = -1;
            switch (lesson)
            {
                case RogueTutorial.First:
                    text = selected >= 0 ? Lang.Get("Выбери отмеченную клетку.") :
                        Lang.Get("Выбери белую фигуру. Отметки покажут, куда она может пойти.");
                    break;
                case RogueTutorial.SelectPiece:
                    target = board;
                    text = run.ComputerTurn ? Lang.Get("Чёрные ходят. Дождись ответа соперника.") : selected >= 0 ?
                        Lang.Get("Выбери отмеченную клетку.") :
                        Lang.Get("Выбери белую фигуру. Отметки покажут, куда она может пойти.");
                    if (!run.ComputerTurn && game.Legal.Count > 0)
                    {
                        int index = game.Legal.FindIndex(move => move.From == selected);
                        square = index >= 0 ? game.Legal[index].To : game.Legal[0].From;
                    }
                    break;
                case RogueTutorial.Capture:
                    text = Lang.Get("Взятия дают очки, потери их отнимают. Нажми на фигуру, чтобы узнать её свойства.");
                    break;
                case RogueTutorial.Lives:
                    text = Lang.Get("Поражение или два пата подряд отнимают одну жизнь. Когда сердце опустеет, забег закончится.");
                    break;
                case RogueTutorial.MoveLimit:
                    target = moveBudget;
                    text = Lang.Format("Следи за числом оставшихся ходов. Если счётчик дойдёт до нуля, бой проигран. При победе каждый неиспользованный ход даёт {0} базовых очков.", RogueRun.PointsPerUnusedMove);
                    break;
                case RogueTutorial.Score:
                    text = Lang.Get("Здесь виден общий счёт с множителями сложности. Монеты трать в лавке между боями. Шашки выдаются за победы над боссами и нужны в Шашечной.");
                    break;
                case RogueTutorial.FirstResult:
                    text = run.DraftRoute ? Lang.Format("Вход стоит {0} монет. Победа над боссом восстанавливает все визиты.",run.VisitPrice) :
                        Lang.Get("Итог боя — в центре, журнал — справа. Множитель меняет очки раунда, затем они переходят в общий счёт.");
                    break;
                case RogueTutorial.FirstShop:
                    target = shopView.TutorialItem;
                    text = Lang.Get("Это лавка. Выбери товар, чтобы прочитать его эффект и условия. Покупки стоят монет, а некоторые усиления требуют выбрать фигуру.");
                    break;
                case RogueTutorial.RefreshShop:
                    text = Lang.Get("Здесь можно обновить непроданные товары. Наведи курсор на «Обновить», чтобы узнать шансы выпадения. На базовой сложности выпадают только обычные товары.");
                    break;
                case RogueTutorial.Buffs:
                    text = Lang.Get("Купленные товары отмечены на витрине. Когда будешь готов, нажми «В бой». Можно уйти из лавки и без покупок.");
                    break;
                case RogueTutorial.AfterShop:
                    text = Lang.Get("В справочнике есть стоимость взятий, правила рогалика и все товары лавки. Продолжай по маршруту: впереди Чёрный маршал.");
                    break;
                case RogueTutorial.BossShop:
                    text = Lang.Get("Это последняя лавка перед Чёрным маршалом. Проверь свои товары и жизни, затем переходи к бою.");
                    break;
                case RogueTutorial.Boss:
                    target = bossBrief;
                    text = Lang.Get("Вот Чёрный маршал. Слева указаны его подкрепления, особые условия и награда в шашках. Проверь лимит ходов и поставь мат.");
                    break;
                default:
                    text = Lang.Get("Маршал устоял. Чтобы открыть следующую сложность, нужно победить первого босса в базовом забеге. Попробуй снова в новом забеге.");
                    break;
            }

            var focus = target != null && target.Visible && target.Parent != null
                ? RectangleToClient(target.Parent.RectangleToScreen(target.Bounds)) : Rectangle.Empty;
            if (target == board && !focus.IsEmpty)
                focus = square >= 0 ? RectangleToClient(board.RectangleToScreen(board.SquareBounds(square))) :
                    new Rectangle(focus.Left + focus.Width / 4, focus.Bottom - focus.Height / 4, focus.Width / 2, focus.Height / 4);
            bool shopping = shopView.Visible;
            bool last = lesson == RogueTutorial.BossResult;
            TutorialDialogue active;
            if (shopping)
            {
                tutorial.Hide();
                shopView.ShowTutorial(text, last);
                active = shopView.Tutorial;
            }
            else
            {
                shopView.ShowTutorial(null);
                tutorial.Present(text, last);
                LayoutPiecePreview();
                active = tutorial;
            }
            if (focus.IsEmpty) tutorialArrow.Hide();
            else
            {
                var panel = RectangleToClient(active.Parent.RectangleToScreen(active.Bounds));
                tutorialArrow.PointAt(focus, panel);
            }
        }
    }
}

