using System;
using System.Collections.Generic;
using K=Vergil945.EmperorRules;
using R=Vergil945.Rules;

namespace Vergil945
{
    // 关键词独立于正文翻页。只展开技能直接关联的状态，避免说明互相引用形成循环。
    internal sealed class ForecastTerms
    {
        const int Limit=6;
        readonly List<int> ids=new();
        readonly List<(int id,string title,List<ForecastPages.Line> lines)> cards=new();
        readonly List<(int top,int bottom)> pages=new();
        internal int Count=>pages.Count;

        internal ForecastTerms(int skill,ForecastPages body,IEnumerable<int> linked,
            Func<int,(string name,string detail)> resolve){
            var seen=new HashSet<int>();
            void Include(int id){if(id>0&&seen.Add(id))ids.Add(id);}
            if(linked!=null)foreach(int id in linked)Include(id);
            if(body!=null)foreach(var page in body.Pages)
                foreach(var line in page)foreach(var icon in line.Icons)Include(icon.id);
            void Add(int id,string title,string detail){
                var book=new ForecastPages(0,detail,Limit);
                foreach(var page in book.Pages)if(page.Count>0)cards.Add((id,title,page));
            }
            var (name,rule)=ForecastPanel.Keyword(skill);
            int priority=skill switch{
                R.Drown or R.Funeral=>R.Blind,
                K.Fist or K.March=>K.Swarm,
                K.Rustle=>97264001,_=>0
            };
            if(priority!=0&&ids.Remove(priority))ids.Insert(0,priority);
            // 截除、红币等专属机制先展示。状态型关键词直接显示状态表原文。
            if(priority==0&&name!="拼点")Add(0,name,rule);
            foreach(int id in ids){
                var (title,detail)=resolve(id);
                if(!string.IsNullOrWhiteSpace(title)&&!string.IsNullOrWhiteSpace(detail))
                    Add(id,title,detail);
            }
            if(cards.Count==0)Add(0,name,rule);
            // 两个短词条合起来至多五行时同屏展示，让首屏同时看到机制和状态。
            for(int i=0;i<cards.Count;i++){
                int top=i,bottom=-1;
                if(i+1<cards.Count&&cards[i].title!=cards[i+1].title&&
                    cards[i].lines.Count+cards[i+1].lines.Count<=Limit-1)bottom=++i;
                pages.Add((top,bottom));
            }
        }

        internal ForecastPanel.Part[] Render(int side,int page){
            int index=page%Count,x=side*766;
            var (top,bottom)=pages[index];
            var s=new ForecastPanel.Sheet();
            void Draw(int card,int y){
                var (id,title,lines)=cards[card];
                if(id>0){
                    s.Add(ForecastPanel.Buff,x-125,y,24,24,text:id.ToString());
                    s.Add(ForecastPanel.Body,x+18,y,242,28,0xffda65,text:title,font:22);
                }else s.Print(title,x,y,272,23,0xffda65);
                ForecastPages.Draw(s,lines,x,y+27);
            }
            Draw(top,220);
            if(bottom>=0){
                int y=255+cards[top].lines.Count*25;
                s.Add(ForecastPanel.Block,x,y-16,278,1,0x805736);
                Draw(bottom,y);
            }
            int first=ids.IndexOf(cards[top].id),second=bottom<0?-1:ids.IndexOf(cards[bottom].id);
            int current=first<0?second:first;
            int start=Math.Max(0,Math.Min(current-4,ids.Count-9));
            for(int i=start;i<Math.Min(start+9,ids.Count);i++){
                int at=x-127+(i-start)*25;
                bool visible=i==first||i==second;
                s.Add(ForecastPanel.Buff,at,415,20,20,alpha:visible||current<0?255:165,text:ids[i].ToString());
                if(visible)s.Add(ForecastPanel.Block,at,428,20,2,0xffce55);
            }
            if(Count>1)s.Print((index+1)+" / "+Count,x+115,415,60,16,0xffda65);
            return s.Parts.ToArray();
        }
    }
}
