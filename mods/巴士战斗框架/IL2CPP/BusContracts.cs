// 子模组只引用此程序集。初始化发生在后台线程，不要在这里操作场景和 UI。
using System;
using System.Collections.Generic;

namespace BusCombat.Runtime
{
    public interface IBusModule : IDisposable
    {
        void Start(BusContext game);
    }

    public sealed class BusMethod
    {
        public string Signature {get;}
        public uint ParameterCount {get;}
        public bool IsStatic {get;}
        public uint Token {get;}
        public BusMethod(string signature,uint parameterCount,bool isStatic,uint token)
        {
            Signature=signature;
            ParameterCount=parameterCount;
            IsStatic=isStatic;
            Token=token;
        }
    }
    public delegate IReadOnlyList<BusMethod> FindMethods(string assembly,string ns,string type,string name);

    public sealed class BusContext
    {
        public const int ApiVersion = 1;
        readonly Dictionary<string,int> levels;
        public FindMethods Methods {get;}
        public BusContext(IDictionary<string,int> levels, FindMethods methods)
        {
            Methods=methods ?? throw new ArgumentNullException(nameof(methods));
            this.levels=new Dictionary<string,int>(levels,StringComparer.Ordinal);
            if(!this.levels.ContainsKey("Success")) throw new ArgumentException("缺少成功骰级");
        }

        // 按游戏枚举名寻址，不依赖热更后的枚举顺序。
        public int GetLevel(string result) => levels[result];
        public bool Holds(string defence,string attack) =>
            GetLevel(defence)>=Math.Max(GetLevel("Success"),GetLevel(attack));
    }
}
