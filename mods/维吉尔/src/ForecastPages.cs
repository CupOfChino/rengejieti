using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using K=Vergil945.EmperorRules;

namespace Vergil945
{
    // 将状态标记与紧随的名称当成一个排版单元。行内坐标由游戏和离线预览共用。
    internal sealed class ForecastPages
    {
        internal const int Limit=10,Seconds=5;
        internal readonly List<List<Line>> Pages=new();
        internal readonly string Source;
        internal sealed class Line {
            internal string Text;
            internal bool Mark;
            internal int Width;
            internal readonly List<(int offset,int length,int id,int rgb)> Icons=new();
        }
        static readonly Regex Tags=new(@"\[\[buff:(\d+)\]\](?:<color=#([0-9a-f]{6})(?:[0-9a-f]{2})?>([^<]+)</color>)?|</?(?:color|b|i|size|u|material)(?:=[^>]*)?>",RegexOptions.IgnoreCase);
        static readonly Regex Stage=new(@"\[\[stage:([^\]]+)\]\]");
        static string Roman(Match m)=>m.Groups[1].Value switch{"I"=>"Ⅰ","II"=>"Ⅱ","III"=>"Ⅲ","IV"=>"Ⅳ","V"=>"Ⅴ",var s=>s};
        static string Parse(string raw,Dictionary<int,(int length,int id,int rgb)> icons){
            int removed=0;
            return Tags.Replace(raw,m=>{
                var label=m.Groups[3].Value;
                if(int.TryParse(m.Groups[1].Value,out int id)&&id>0){
                    int color=label.Length>0?Convert.ToInt32(m.Groups[2].Value,16):0xffda65;
                    icons[m.Index-removed]=(Math.Max(1,label.Length),id,color);
                }
                removed+=m.Length-label.Length;
                return label;
            });
        }
        static bool IsKey(int id,string sentence)=>id switch {
            K.Feast or K.Sever or K.Banquet=>sentence.Contains("每有1枚不可摧毁硬币")||sentence.Contains("per opposing Unbreakable Coin"),
            K.Guard=>sentence.Contains("本技能指向的目标")||sentence.Contains("the target of this skill"),
            K.Heart=>sentence.Contains("[不可改变拼点目标]")||sentence.Contains("[Clash target locked]"),
            K.Scourge=>sentence.Contains("全部充能")||sentence.Contains("all Charge"),
            K.Whip=>sentence.Contains("拼点失败")||sentence.Contains("Clash Loss"),
            K.March=>sentence.Contains("另施加")||sentence.Contains("additional stacks of Offensive"),
            K.Rustle=>sentence.Contains("引爆")||sentence.Contains("Tremor Burst"),
            K.Fist=>sentence.Contains("随机异常")||sentence.Contains("one random effect"),
            _=>false
        };
        const int IconUnits=12;
        static int Units(char c)=>c<128?(c==' '?4:6):c=='　'?7:10;
        static int Width(string s,int offset,int length){
            int w=0;
            for(int i=offset;i<offset+length;i++)w+=Units(s[i]);
            return w;
        }
        static int Pixels(int units)=>(units*18+5)/10;
        // 一行 156 单位，给图标和句末标点留出 22。只缩放能在 18～12 号字内放下的完整名称。
        const int LabelLimit=156-IconUnits-10;
        static int LabelWidth(int units)=>units<=LabelLimit*18/12?Math.Min(LabelLimit,units):units;
        // 数值、骰式与英文单词一起换行，避免把 +10% 留成两行的 +1 和 0%。
        static readonly Regex Word=new(@"\G(?:(?:另|额外)?(?:施加|获得|消耗|每有)?\d+层|（至多(?:额外)?[+\-]?\d+[%％]?）|不可摧毁硬币|精神衰弱|精神枯竭|(?:伤害|基础威力|攻击容量)?[ ]?[+＋\-−]?\d+(?:[dD.]\d+)?[%％]?|攻击容量|基础威力|[A-Za-z]+(?:['-][A-Za-z]+)*)");
        static int Run(string s,int i,int stop){
            char c=s[i];
            if(c>127&&"＋−伤基攻另额施获消每（不精".IndexOf(c)<0)return 1;
            int n=Word.Match(s,i,stop-i).Length;
            return n>0&&n<=25?n:1;
        }
        const string Punct="。！？，、；：）】]%.,!?";
        static int Trailing(string text,int from,int stop){
            int end=from;
            while(end<stop&&Punct.IndexOf(text[end])>=0)end++;
            return Width(text,from,end-from);
        }
        public ForecastPages(int id,string raw,int limit=Limit){
            var paragraphs=Stage.Replace(raw??"",Roman).Replace("\r","")
                .Replace("\u2063","").Replace("\u2064","").Split('\n');
            var page=new List<Line>();Pages.Add(page);
            bool marked=false;
            for(int row=0;row<paragraphs.Length;row++){
                var icons=new Dictionary<int,(int length,int id,int rgb)>();
                string paragraph=paragraphs[row]=Parse(paragraphs[row],icons);
                if(paragraph.Length==0)continue;
                int begin=0,end=-1;
                if(!marked){
                    int start=0;
                    for(int j=0;j<paragraph.Length;j++){
                        if(j<paragraph.Length-1&&paragraph[j]!='。'&&paragraph[j]!='.')continue;
                        if(IsKey(id,paragraph.Substring(start,j-start+1))){begin=start;end=j+1;marked=true;break;}
                        start=j+1;
                    }
                }
                var lines=new List<Line>();
                for(int pos=0;pos<paragraph.Length;){
                    bool key=pos>=begin&&pos<end;
                    int stop=pos<begin?begin:key?end:paragraph.Length;
                    int units=0,i=pos;
                    while(i<stop){
                        bool icon=icons.TryGetValue(i,out var token);
                        int n=icon?Math.Min(stop-i,token.length):Run(paragraph,i,stop);
                        if(!icon&&n>1){
                            for(int j=1;j<n;j++)if(icons.ContainsKey(i+j)){n=j;break;}
                        }
                        int width=Width(paragraph,i,n);
                        if(icon)width=IconUnits+LabelWidth(width);
                        // 外部技能可能把一整句包在色标中。超长名称也要保证能推进。
                        if(width>156){n=1;width=IconUnits+Units(paragraph[i]);}
                        int tail=Trailing(paragraph,i+n,stop);
                        // 层数与紧邻的图标、名称能排进一行时，一起换行。
                        if(!icon&&paragraph[i+n-1]=='层'&&icons.TryGetValue(i+n,out var next)&&i+n+next.length<=stop){
                            int label=IconUnits+LabelWidth(Width(paragraph,i+n,next.length))+Trailing(paragraph,i+n+next.length,stop);
                            if(width+label<=156)tail=label;
                        }
                        if(i>pos&&units+width+tail>156)break;
                        units+=width;i+=n;
                    }
                    var line=new Line{Text=paragraph.Substring(pos,i-pos),Mark=key};
                    for(int j=pos;j<i;j++)if(icons.TryGetValue(j,out var part))
                        line.Icons.Add((j-pos,Math.Min(i-j,part.length),part.id,part.rgb));
                    line.Width=Pixels(units);
                    lines.Add(line);pos=i;
                }
                // 段号与第一条命中说明尽量同行翻页，短段与重点句保持完整。
                bool stage=paragraph[0]>='Ⅰ'&&paragraph[0]<='Ⅹ';
                if(page.Count>0&&lines.Count<=limit&&page.Count+lines.Count+(stage&&lines.Count==1?1:0)>limit){
                    page=new List<Line>();Pages.Add(page);
                }
                foreach(var line in lines){
                    if(page.Count==limit){page=new List<Line>();Pages.Add(page);}
                    page.Add(line);
                }
            }
            Source=string.Join("\n",paragraphs);
        }
        internal static void Draw(ForecastPanel.Sheet sheet,List<Line> lines,int x,int y){
            foreach(var line in lines){
                int color=line.Mark?0xff5148:line.Text.StartsWith("[")?0x9be2f4:0xffefd5;
                int at=0,units=0;
                void TextTo(int end,int rgb,bool label=false){
                    if(end<=at)return;
                    int start=Pixels(units);
                    int span=Width(line.Text,at,end-at);
                    units+=label?LabelWidth(span):span;
                    int w=Pixels(units)-start;
                    sheet.Add(ForecastPanel.Body,x-141+start+w/2,y,w,25,rgb,0,255,line.Text.Substring(at,end-at),18);
                    at=end;
                }
                foreach(var icon in line.Icons){
                    TextTo(icon.offset,color);
                    sheet.Add(ForecastPanel.Buff,x-141+Pixels(units)+10,y,18,18,text:icon.id.ToString());
                    units+=IconUnits;
                    TextTo(icon.offset+icon.length,line.Mark?color:icon.rgb,true);
                }
                TextTo(line.Text.Length,color);
                if(line.Mark)sheet.Add(ForecastPanel.Block,x-141+line.Width/2,y+11,line.Width,2,color);
                y+=25;
            }
        }
        internal ForecastPanel.Part[] Render(int side,int index){
            var sheet=new ForecastPanel.Sheet();
            int x=side*437;
            Draw(sheet,Pages[index%Pages.Count],x,185);
            if(Pages.Count>1){
                sheet.Print((index%Pages.Count+1)+" / "+Pages.Count,x,437,120,16,0xffda65);
                for(int i=0;i<Pages.Count;i++)sheet.Add(ForecastPanel.Block,x+(2*i+1-Pages.Count)*10,454,16,3,
                    i==index%Pages.Count?0xffce55:0x704f31);
            }
            return sheet.Parts.ToArray();
        }
    }
}
