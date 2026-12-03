using System.Text.Json;
using Talenro.Observation.CloseGuardian;
using Xunit;
namespace Talenro.Demo.Tests;

public class GuardianManifestTests
{
    internal const string Digest="6ecb34d2bfaa24553249ca341e285b53bfb50db017128f0ca8a12da9780c5a0c";
    internal static ManifestInput Input()
    {
        using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures/guardian-manifest-v1.json")));
        return new(doc.RootElement.EnumerateObject().Select(p=>new ManifestField(p.Name,p.Value.ValueKind switch {
            JsonValueKind.Number=>(object)p.Value.GetInt64(),JsonValueKind.String=>p.Value.GetString()!,
            _=>p.Value.EnumerateObject().Select(e=>KeyValuePair.Create(e.Name,e.Value.GetString()!)).ToArray()
        })).ToArray());
    }
    internal static ManifestInput Change(ManifestInput i,string name,object value)=>new(i.Fields.Select(f=>f.Name==name?new ManifestField(name,value):f).ToArray());
    internal static ReviewedManifest Manifest()=>ReviewedManifest.Parse(Input(),Digest).Value!;
    [Fact] public void CanonicalManifestGolden()
    {
        using var golden=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures/guardian-manifest-v1-golden.json")));
        var r=ReviewedManifest.Parse(Input(),Digest);Assert.Equal(AdapterStatus.Success,r.Status);
        Assert.Equal(Convert.FromHexString(golden.RootElement.GetProperty("Hex").GetString()!),r.Value!.CanonicalBytes());
        Assert.False(r.Value.LiveEligible);Assert.Equal(Digest,r.Value.Digest);
    }
    [Fact] public void EveryMissingExtraDuplicateOrWrongTypeFieldRejects()
    {
        var input=Input();
        foreach(var field in input.Fields)
        {
            Assert.Null(ReviewedManifest.Parse(new(input.Fields.Where(f=>f!=field).ToArray()),Digest).Value);
            Assert.Null(ReviewedManifest.Parse(new([..input.Fields,field]),Digest).Value);
            Assert.Null(ReviewedManifest.Parse(Change(input,field.Name,new object()),Digest).Value);
        }
        Assert.Null(ReviewedManifest.Parse(new([..input.Fields,new("Unknown",1L)]),Digest).Value);
    }
    [Theory][InlineData("AppCommand")][InlineData("HelperCommand")]
    public void ExactCommandWhitespace(string name)
    {
        var i=Input();var command=(string)i.Fields.Single(f=>f.Name==name).Value;
        foreach(var bad in new[]{command.TrimEnd(),command+" ",command.Replace("\"", "")})
            Assert.Throws<ArgumentException>(()=>ReviewedManifest.Encode(Change(i,name,bad)));
    }
    [Theory][InlineData("CandidateRoot","C:\\fixture\\..\\app")][InlineData("HelperRoot","C:\\fixture\\helper.")]
    [InlineData("UserSid","")][InlineData("Mode","Live")][InlineData("SourceCommit","bad")]
    public void MalformedValuesRejectBeforeDigest(string name,string value)=>
        Assert.Throws<ArgumentException>(()=>ReviewedManifest.Encode(Change(Input(),name,value)));
    [Fact] public void FixedMapsAndDeadlineValuesCannotBeSubstituted()
    {
        foreach(var name in new[]{"Sources","Launcher","HelperArtifacts","AppArtifacts"})
        {
            var map=(KeyValuePair<string,string>[])Input().Fields.Single(f=>f.Name==name).Value;
            Assert.Throws<ArgumentException>(()=>ReviewedManifest.Encode(Change(Input(),name,new[]{KeyValuePair.Create("../fake",new string('4',64))})));
            Assert.Throws<ArgumentException>(()=>ReviewedManifest.Encode(Change(Input(),name,map.Concat([map[0]]).ToArray())));
            Assert.Throws<ArgumentException>(()=>ReviewedManifest.Encode(Change(Input(),name,map.Select(x=>x.Key==map[0].Key?KeyValuePair.Create(x.Key,x.Value+"x"):x).ToArray())));
        }
        foreach(var name in new[]{"ReadyMs","BoundMs","ClaimMs","RequestMs","ObservationMs","PhoneMs","PromptMs","WaitMs"})
            Assert.Throws<ArgumentException>(()=>ReviewedManifest.Encode(Change(Input(),name,1L)));
    }
    [Fact] public void DigestAndDefensiveCopiesPreventPostcheckMutation()
    {
        var input=Input();var m=ReviewedManifest.Parse(input,Digest).Value!;
        ((KeyValuePair<string,string>[])input.Fields.Single(f=>f.Name=="AppArtifacts").Value)[0]=new("bad","bad");
        var bytes=m.CanonicalBytes();bytes[0]^=1;
        Assert.Equal(Digest,m.Digest);Assert.Equal(6,m.AppArtifacts.Count);Assert.Equal(6,m.CanonicalBytes()[0]);
        Assert.Null(ReviewedManifest.Parse(Input(),new string('0',64)).Value);
    }
    internal static ManifestObservation Observation(ReviewedManifest m)=>new(Input(),false,m.UserSid,m.SessionId,0,
        m.RequiredPaths.Select(p=>new PathObservation(p,true,false)).ToArray());
    [Fact] public void PreflightRequiresAllAncestorsOrdinaryTokenAndUnchangedPins()
    {
        var m=Manifest();var o=Observation(m);Assert.True(m.VerifyObservation(o));
        Assert.False(m.VerifyObservation(o with {Elevated=true}));Assert.False(m.VerifyObservation(o with {TargetCount=1}));
        Assert.False(m.VerifyObservation(o with {UserSid="other"}));Assert.False(m.VerifyObservation(o with {SessionId=2}));
        foreach(var p in o.Paths)
        {
            Assert.False(m.VerifyObservation(o with {Paths=o.Paths.Where(x=>x!=p).ToArray()}));
            Assert.False(m.VerifyObservation(o with {Paths=o.Paths.Select(x=>x==p?x with {Reparse=true}:x).ToArray()}));
        }
        Assert.False(m.VerifyObservation(o with {Values=Change(Input(),"SourceCommit",new string('2',40))}));
    }
}
