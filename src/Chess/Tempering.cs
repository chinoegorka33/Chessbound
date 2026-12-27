using System;
namespace ClassicChess
{
    internal sealed record Temper(int Id,int Moves=0,int Takes=0,Kind Passenger=Kind.None,Temper Guest=null,int Key=-1)
    {
        public static readonly string[] Names={"Без закалки","Пикинёр","Жнец","Комета","Иноходец","Фонарщик","Гепард","Перемёт","Цитадель","Наследница"};
        public static readonly string[] Lore={"Обычные ходы.","Шагает вбок или по диагонали вперёд. Берёт прямо перед собой.","Шагает вбок на одну клетку или вперёд на одну или две. Бьёт по передней диагонали и возвращается.","Ходит прыжком 4×2. Берёт только прыжком 3×1.","Прыгает на две клетки по прямой. После двух взятий осваивает прыжок 3×2.","Скользит по диагонали и шагает на любую соседнюю клетку.","Скользит по диагонали или прыгает на 3×2.","При взятии перелетает через цель на свободную клетку сразу за ней.","Шагает вокруг себя или на две клетки по диагонали. Принимает союзника и получает его ходы. При падении забирает врага с собой и выпускает гарнизон.","Ходит как ферзь до четырёх клеток. На седьмом ходу получает корону, затем за четыре взятия осваивает прыжок коня."};
        public string Name => Id==9 && Moves>=7 ? Takes>=4 ? "Императрица" : "Венценосная" : Id==4 && Takes>=2 ? "Грозовой иноходец" : Names[Id];
    }
    internal sealed partial class Position
    {
        private readonly Temper[] forms;
        public Temper Form(int sq)=>forms==null || sq<0 ? null : forms[sq];
        public Position WithForms(Temper[] f)=>new Position(board,Side,rights,enPassant,QuietPly,Hero,HeroLevel,HeroReady,HeroTarget,BonusSquare,blackQueenLimit,obstacles,Training,f,armyLimit,LegacyHero,Rules);
        private bool Clear(int from,int to)
        {
            int step=Math.Sign(to%Size-from%Size)+Size*Math.Sign(to/Size-from/Size);
            for(int i=from+step;i!=to;i+=step) if(!IsEmpty(i)) return false;
            return true;
        }
        public bool Reach(int from,int to,bool attack)=>Reach(from,to,attack,PieceKind(board[from]),Form(from));
        private bool Reach(int from,int to,bool attack,Kind kind,Temper f)
        {
            if(from==to || to<0) return false;
            int x=to%Size-from%Size,y=to/Size-from/Size,a=Math.Abs(x),b=Math.Abs(y),d=Math.Max(a,b);
            y *= Math.Sign(board[from]);
            bool line=a==0 || b==0, diagonal=a==b, knight=a*b==2, leap=a*b==6 && d==3;
            switch(f?.Id??0){
                case 1:return attack ? x==0 && y==1 : a==1 && (y==0 || y==1);
                case 2:return attack ? a==1 && y==1 : a==1 && y==0 || x==0 && (y==1 || y==2 && IsEmpty(from+Size*Math.Sign(board[from])));
                case 3:return attack ? a*b==3 : a*b==8 && d==4;
                case 4:return line && d==2 || f.Takes>=2 && leap;
                case 5:return d==1 || diagonal && Clear(from,to);
                case 6:return leap || diagonal && Clear(from,to);
                case 7:int landing=BeyondTarget(from,to);return line && Clear(from,to) && (!attack || landing>=0 && IsEmpty(landing));
                case 8:return d==1 || diagonal && d==2 || f.Passenger!=Kind.None && Reach(from,to,attack,f.Passenger,f.Guest);
                case 9:return f.Takes>=4 && knight || (line||diagonal) && (f.Moves>=7 || d<=4) && Clear(from,to);
            }
            return kind switch {Kind.Pawn=>attack ? a==1 && y==1 : x==0 && y==1,Kind.Knight=>knight,Kind.King=>d==1,Kind.Bishop=>diagonal && Clear(from,to),Kind.Rook=>line && Clear(from,to),Kind.Queen=>(line||diagonal) && Clear(from,to),_=>false};
        }
        // The landing square uses absolute board coordinates, even for Black.
        private int BeyondTarget(int from,int to) =>
            Square(to%Size+Math.Sign(to%Size-from%Size),to/Size+Math.Sign(to/Size-from/Size));

        internal int Landing(Move m)
        {
            if(!IsCapture(m))return m.To;
            if(Form(m.To)?.Id==8)return -1;
            return Form(m.From)?.Id switch {2=>m.From,7=>BeyondTarget(m.From,m.To),_=>m.To};
        }
        private Temper[] UpdateForms(Move m,int[] next)
        {
            if(forms==null)return null;
            var f=Form(m.From); var target=Form(m.To);
            if(f==null && target==null && m.Special!=Special.EnPassant)return forms;
            var result=(Temper[])forms.Clone();
            result[m.From]=result[m.To]=null;
            if(m.Special==Special.EnPassant)result[m.To-Size*Side]=null;
            if(target?.Id==8){
                if(Math.Sign(board[m.To])==Side){next[m.To]=Side*(int)Kind.Rook;result[m.To]=target with {Passenger=PieceKind(board[m.From]),Guest=f};}
                else {next[m.To]=-Side*(int)target.Passenger;result[m.To]=target.Guest;}
            }else if(PromotionForm(m) is Temper promoted){
                result[m.To]=promoted;
            }else if(f!=null){
                int dest=m.To; bool capture=IsCapture(m);
                if(capture && f.Id==2)dest=m.From;
                if(capture && f.Id==7)dest=BeyondTarget(m.From,m.To);
                if(dest!=m.To){next[dest]=next[m.To];next[m.To]=0;}
                result[dest]=f with { Moves=f.Id==9 ? Math.Min(7,f.Moves+1):0,Takes=f.Takes+(capture && (f.Id==9 && f.Moves>=7 && f.Takes<4 || f.Id==4 && f.Takes<2)?1:0)};
            }
            return result;
        }
    }
}
