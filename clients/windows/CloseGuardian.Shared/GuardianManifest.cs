using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
namespace Talenro.Observation.CloseGuardian;

public sealed record ManifestField(string Name,object Value);
public sealed record ManifestInput(IReadOnlyList<ManifestField> Fields);
public sealed record PathObservation(string Path,bool Exists,bool Reparse);
public sealed record ManifestObservation(ManifestInput Values,bool Elevated,string UserSid,int SessionId,int TargetCount,IReadOnlyList<PathObservation> Paths);

// Only the explicitly synthetic schema is available. No ambient inputs/native discovery.
public sealed class ReviewedManifest
{
    private static readonly string[] Names=["Schema","Mode","SourceCommit","Sources","Launcher","HelperProfile","HelperArtifacts","AppArtifacts","CandidateRoot","HelperRoot","ReceiptRoot","AppCommand","HelperCommand","UserSid","SessionId","ReadyMs","BoundMs","ClaimMs","RequestMs","ObservationMs","PhoneMs","PromptMs","WaitMs"];
    private static readonly string[] Apps=["Talenro.Demo.App.exe","Talenro.Demo.App.dll","Talenro.Demo.Core.dll","Views/AccountPage.xbf","Talenro.Demo.App.deps.json","Talenro.Demo.App.runtimeconfig.json"];
    private static readonly string[] Helpers=["Talenro.CloseGuardian.exe","Talenro.CloseGuardian.dll","Talenro.CloseGuardian.deps.json","Talenro.CloseGuardian.runtimeconfig.json"];
    private static readonly string[] LauncherKeys=["CommandName","CommandType","ImplementingType","PowerShellVersion","Edition","AssemblyName","AssemblyVersion","FileVersion","Sha256"];
    private static readonly long[] Limits=[10000,10000,290000,300000,360000,60000,210000,2000];
    private static readonly UTF8Encoding Utf8=new(false,true);
    private readonly byte[] canonical;
    public string Digest {get;}
    public bool LiveEligible=>false;
    public string UserSid {get;}
    public int SessionId {get;}
    public string AppPath {get;}
    public string HelperPath {get;}
    public string AppCommand {get;}
    public string HelperCommand {get;}
    public IReadOnlyDictionary<string,string> AppArtifacts {get;}
    public IReadOnlyList<string> RequiredPaths {get;}
    private ReviewedManifest(Dictionary<string,object> f,byte[] bytes,string digest)
    {
        canonical=bytes;Digest=digest;UserSid=(string)f["UserSid"];SessionId=checked((int)(long)f["SessionId"]);
        AppPath=(string)f["CandidateRoot"]+"\\Talenro.Demo.App.exe";HelperPath=(string)f["HelperRoot"]+"\\Talenro.CloseGuardian.exe";
        AppCommand=(string)f["AppCommand"];HelperCommand=(string)f["HelperCommand"];
        AppArtifacts=new ReadOnlyDictionary<string,string>((Dictionary<string,string>)f["AppArtifacts"]);
        var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string path){while(path.Length>=3){paths.Add(path);var i=path.LastIndexOf('\\');if(i<3){paths.Add(path[..3]);break;}path=path[..i];}}
        foreach(var root in new[]{"CandidateRoot","HelperRoot","ReceiptRoot"})Add((string)f[root]);
        foreach(var name in Apps)Add((string)f["CandidateRoot"]+"\\"+name.Replace('/','\\'));
        foreach(var name in Helpers)Add((string)f["HelperRoot"]+"\\"+name);
        // Synthetic profile declares its source and launcher fixtures under these roots.
        foreach(var name in ((Dictionary<string,string>)f["Sources"]).Keys)Add((string)f["CandidateRoot"]+"\\"+name.Replace('/','\\'));
        Add((string)f["HelperRoot"]+"\\"+((Dictionary<string,string>)f["Launcher"])["AssemblyName"]);
        RequiredPaths=Array.AsReadOnly(paths.Order(StringComparer.Ordinal).ToArray());
    }
    public byte[] CanonicalBytes()=>canonical.ToArray();
    public static AdapterResult<ReviewedManifest> Parse(ManifestInput input,string reviewedDigest)
    {
        try{
            var f=Validate(input);var bytes=Serialize(f);var digest=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            if(!GuardianValidation.Hex(reviewedDigest,64)||digest!=reviewedDigest)throw new ArgumentException();
            return new(AdapterStatus.Success,new(f,bytes,digest),"");
        }catch{return new(AdapterStatus.Rejected,null,"ManifestRejected");}
    }
    public static byte[] Encode(ManifestInput input)=>Serialize(Validate(input));
    public bool VerifyObservation(ManifestObservation o,bool preLaunch=true)
    {
        try{
            if(o is null||o.Elevated||o.UserSid!=UserSid||o.SessionId!=SessionId||o.TargetCount<0||
                (preLaunch&&o.TargetCount!=0)||!Encode(o.Values).AsSpan().SequenceEqual(canonical)||o.Paths.Count!=RequiredPaths.Count)return false;
            var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return o.Paths.All(p=>p is not null&&p.Exists&&!p.Reparse&&paths.Add(p.Path))&&paths.SetEquals(RequiredPaths);
        }catch{return false;}
    }
    private static bool Text(string? s)=>s is {Length: >0 and <=4096}&&!s.Any(char.IsControl)&&Utf8.GetByteCount(s)<=16384;
    private static bool Segment(string s)=>Text(s)&&s is not ("." or "..")&&!s.EndsWith('.')&&!s.EndsWith(' ')&&
        s.IndexOfAny(['<','>',':','"','|','?','*','/','\\'])<0&&
        !Regex.IsMatch(s.Split('.')[0],"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static bool Relative(string s)=>s.Length<=4096&&s.Split('/').All(Segment);
    private static bool Root(string s)=>s.Length>3&&char.IsAsciiLetter(s[0])&&s[1]==':'&&s[2]=='\\'&&s[3..].Split('\\').All(Segment);
    private static void Need(bool value){if(!value)throw new ArgumentException("ManifestRejected");}
    private static Dictionary<string,object> Validate(ManifestInput input)
    {
        try{
            Need(input?.Fields is not null&&input.Fields.Count==Names.Length);
            var fields=new Dictionary<string,object>(StringComparer.Ordinal);
            foreach(var f in input!.Fields){Need(f is not null&&Names.Contains(f.Name,StringComparer.Ordinal)&&fields.TryAdd(f.Name,f.Value));}
            string S(string n){Need(fields[n] is string s&&Text(s));return (string)fields[n];}
            long N(string n){Need(fields[n] is long);return (long)fields[n];}
            Dictionary<string,string> Map(string n,string[]? expected,bool hashes)
            {
                Need(fields[n] is IReadOnlyList<KeyValuePair<string,string>> rows&&rows.Count is >0 and <=64);
                var map=new Dictionary<string,string>(StringComparer.Ordinal);var distinct=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach(var pair in (IReadOnlyList<KeyValuePair<string,string>>)fields[n]){
                    Need(Relative(pair.Key)&&Text(pair.Value)&&distinct.Add(pair.Key)&&map.TryAdd(pair.Key,pair.Value));
                    if(hashes)Need(GuardianValidation.Hex(pair.Value,64));
                }
                if(expected is not null)Need(map.Count==expected.Length&&expected.All(map.ContainsKey));
                fields[n]=map;return map;
            }
            Need(N("Schema")==1&&S("Mode")=="SyntheticOnly"&&GuardianValidation.Hex(S("SourceCommit"),40));
            Map("Sources",null,true);var launcher=Map("Launcher",LauncherKeys,false);
            Need(launcher["CommandName"]=="Microsoft.PowerShell.Management\\Start-Process"&&launcher["CommandType"]=="Cmdlet"&&
                launcher["ImplementingType"]=="Microsoft.PowerShell.Commands.StartProcessCommand"&&launcher["Edition"]=="Core"&&
                launcher["AssemblyName"]=="Microsoft.PowerShell.Commands.Management.dll"&&GuardianValidation.Hex(launcher["Sha256"],64));
            foreach(var n in new[]{"PowerShellVersion","AssemblyVersion","FileVersion"})Need(Version.TryParse(launcher[n],out _));
            Need(S("HelperProfile")=="mock-framework-dependent-v1");Map("HelperArtifacts",Helpers,true);Map("AppArtifacts",Apps,true);
            foreach(var n in new[]{"CandidateRoot","HelperRoot","ReceiptRoot"})Need(Root(S(n)));
            Need(new[]{S("CandidateRoot"),S("HelperRoot"),S("ReceiptRoot")}.Distinct(StringComparer.OrdinalIgnoreCase).Count()==3);
            Need(S("AppCommand")=="\""+S("CandidateRoot")+"\\Talenro.Demo.App.exe\" "&&
                S("HelperCommand")=="\""+S("HelperRoot")+"\\Talenro.CloseGuardian.exe\" ");
            Need(Regex.IsMatch(S("UserSid"),@"\AS-1-5-21-(0|[1-9][0-9]*)-(0|[1-9][0-9]*)-(0|[1-9][0-9]*)-(0|[1-9][0-9]*)\z")&&
                S("UserSid").Split('-').Skip(4).All(x=>uint.TryParse(x,out _))&&N("SessionId") is >=0 and <=int.MaxValue);
            for(int i=0;i<Limits.Length;i++)Need(N(Names[15+i])==Limits[i]);
            return fields;
        }catch(ArgumentException){throw;}catch{throw new ArgumentException("ManifestRejected");}
    }
    private static byte[] Serialize(Dictionary<string,object> fields)
    {
        using var stream=new MemoryStream();using var writer=new BinaryWriter(stream,Utf8,true);
        void TextValue(string s){var b=Utf8.GetBytes(s);writer.Write(checked((uint)b.Length));writer.Write(b);}
        foreach(var name in Names){TextValue(name);switch(fields[name]){
            case string s:writer.Write((byte)1);TextValue(s);break;
            case long n:writer.Write((byte)2);writer.Write(n);break;
            case Dictionary<string,string> map:writer.Write((byte)3);writer.Write((uint)map.Count);foreach(var pair in map.OrderBy(p=>p.Key,StringComparer.Ordinal)){TextValue(pair.Key);TextValue(pair.Value);}break;
            default:throw new ArgumentException("ManifestRejected");
        }}
        return stream.ToArray();
    }
    public override string ToString()=>"ReviewedManifest [immutable synthetic policy]";
}
