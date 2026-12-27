using System;
using System.Globalization;
using BusCombat;


namespace Vergil945
{
    // 预览与离线样张共用此处的文案。所有概率均从友方看，单方攻击没有胜率。
    internal sealed class ForecastCard
    {
        internal readonly ClashPower Ally,Enemy;
        internal readonly string Label;
        internal readonly double Chance;
        internal readonly int Grade;
        internal ForecastCard(string label,ClashPower ally,ClashPower enemy){
            Label=label;Ally=ally;Enemy=enemy;
            Chance=ClashForecast.WinChance(ally,enemy);
            Grade=Rank(Chance);
        }
        internal static int Rank(double p)=>p<=.1?0:p<.4?1:p<=.6?2:p<.9?3:4;
        static readonly string[] grades={"绝对劣势","劣势","均势","优势","绝对优势"};
        internal string Verdict=>grades[Grade];
        internal string Percent=>Chance>0&&Chance<.01?"<1%":Chance<1&&Chance>.99?">99%":
            Math.Round(Chance*100,MidpointRounding.AwayFromZero)+"%";
        internal static string Number(double n)=>n.ToString("0.##",CultureInfo.InvariantCulture);
        internal static string Range(ClashPower a,ClashPower b){
            double l=a.Low(b),h=a.High(b);
            return l==h?Number(l):Number(l)+"–"+Number(h);
        }
    }
}
