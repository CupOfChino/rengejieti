using System;
using BusCombat;

public static class RuleChecks
{
    public static int Run()
    {
        int checks = 0;
        void Check(bool value)
        {
            if (!value) throw new Exception("规则检查失败 " + checks);
            checks++;
        }
        var view=new ViewWindow();
        view.Wheel(16);view.Step(1,0,0);
        Check(view.Scale==2&&view.X==0&&view.Y==0);
        view.Step(.02f,.125f,-.25f);
        Check(view.X==-.125f&&view.Y==.25f);
        view.Step(.02f,4,-5);Check(view.X==-.5f&&view.Y==.5f);
        view.Wheel(-25);view.Step(1,0,0);
        Check(view.Scale==1&&view.X==0&&view.Y==0);
        view.Wheel(4);view.Step(.02f,0,0);
        Check(view.Scale>1&&view.Scale<1.5f);
        view.Clear();Check(view.Scale==1&&view.Goal==1&&view.X==0&&view.Y==0);
        Check(DamageStep.Calculate(10,3,500+500+100)==28);
        Check(DamageStep.Calculate(8,0,25+25)==9);
        Check(DamageStep.Calculate(10,-11,100)==0);
        Check(DamageStep.Calculate(10,0,-1100)==0);
        Check(DamageStep.Calculate(int.MaxValue,3,int.MaxValue)==int.MaxValue);
        Check(DamageStep.Calculate(10,0,-25)==10);
        Check(DamageStep.Calculate(0,0,200)==0);
        foreach (int layers in new[]{0,1,4,5,9,10,11,12,13,40,100,int.MaxValue})
        {
            Check(Rupture.Loss(layers) == (int)Math.Ceiling(layers / (layers > 10 ? 3d : 4d)));
            Check(Rupture.Consumption(layers) == (layers == 0 ? 0 : layers <= 10 ? 1 : 3));
        }
        foreach (int percent in new[] {0,1,10,33,50,99,100})
        {
            var effect = new FollowThrough(percent);
            long sum = 0, result = 0;
            foreach (int points in new[] { 0, -1, 1, 1, 8, 20, 18, 100, int.MaxValue })
            {
                sum += Math.Max(0,points);
                result += effect.Damage(points);
                Check(result == (sum * percent + 99) / 100);
            }
            Check(effect.TakeBursts(1, false) == 0 && effect.BurstsLeft == 1);
            Check(effect.TakeBursts(0, true) == 0 && effect.TakeBursts(5,true) == 1);
            Check(effect.TakeBursts(1, true) == 0);
        }
        foreach (int? combat in new int?[] {null, -5, 0, 1, 2, 79, 80, 100, 200})
        foreach (int guard in new[] {0, 1, 5, 18})
        foreach (int support in new[] {0, 2, 9})
        foreach (int raw in new[] {0, 1, 2, 5, 19, 100, int.MaxValue-10})
        {
            var defence = new DiceDefence(guard,combat,support);
            int die = defence.OnRoll(raw);
            Check(die == (combat.HasValue ? raw : Math.Max(0,raw-guard)));
            int before = die+3;
            int percent = Math.Min(50, Math.Max(0, combat.GetValueOrDefault()/2));
            int expected = (int)Math.Ceiling(before * (100m - percent) / 100m);
            Check(defence.BeforeDefence(before) == Math.Max(0,expected-support-(combat.HasValue?guard:0)));
        }
        return checks;
    }
}
