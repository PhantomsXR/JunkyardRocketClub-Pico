namespace JunkyardRocketClub
{
    // Dry-gas ideal properties at room temperature; wet expansion retains the game's
    // effective polytropic exponent. This is not a calibrated gas-specific heat-transfer model.
    public sealed class RocketGasDefinition
    {
        public readonly string id,title,description;public readonly float gasConstant,gamma;
        RocketGasDefinition(string key,string name,float r,float heatRatio,string note){id=key;title=name;gasConstant=r;gamma=heatRatio;description=note;}
        public static readonly RocketGasDefinition Air=new RocketGasDefinition("air","空气",287.05f,1.4f,"熟悉的基准。先用空气取得一次记录，再比较其他气体。");
        public static readonly RocketGasDefinition Nitrogen=new RocketGasDefinition("nitrogen","氮气",296.803f,1.4f,"分子量与空气接近，差异可能很小。适合检查同条件复测。");
        public static readonly RocketGasDefinition Helium=new RocketGasDefinition("helium","氦气",2077.264f,1.6666667f,"相同压力下更轻，但膨胀与排气也会变化。更轻不等于一定飞得更高。");
        public static readonly RocketGasDefinition[] All={Air,Nitrogen,Helium};
        public static RocketGasDefinition Get(string id)=>id=="nitrogen"?Nitrogen:id=="helium"?Helium:Air;
        public static string Normalize(string id)=>Get(id).id;
        public static bool Known(string id)=>string.IsNullOrEmpty(id)||id=="air"||id=="nitrogen"||id=="helium";
    }
}
