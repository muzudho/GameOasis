namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;
using System;
using System.Linq;
using System.Text.Json;
using global::GameOasis.Shared.UniversalForms;
using global::GameOasis.Shared.Gui.UniversalForms;
using Microsoft.Xna.Framework;

internal static class UniversalFormsChecks
{
    public static void Run()
    {
        var form = FormDefinition.Parse("""
        {"schemaVersion":1,"id":"server","fields":[
          {"id":"host","label":"Host","type":"string","required":true},
          {"id":"port","label":"Port","type":"integer","defaultValue":"4081","minimum":1,"maximum":65535},
          {"id":"password","label":"Password","type":"string","secret":true},
          {"id":"enabled","label":"Enabled","type":"boolean","defaultValue":"false"},
          {"id":"mode","label":"Mode","type":"enum","defaultValue":"normal","choices":[{"value":"normal"},{"value":"disabled","isEnabled":false}]},
          {"id":"check","label":"Test connection","type":"action"}]}
        """);
        Require(FormDefinition.Parse(form.ToJson()).Fields.Count == 6,"definition JSON roundtrip");
        var invalidView = new UniversalFormView(new FormSession(form)); invalidView.Click(new Rectangle(100,100,1200,600),new Point(200,500)); Require(invalidView.LastError.Length > 0,"invalid action reports validation error without crashing GUI");
        var session = new FormSession(form); var messages = 0; FormMessage? last = null;
        session.Message += message => { messages++; last = message; };
        Reject(() => session.Submit(),"required input prevents submit");
        Require(session.SetValue("host","example.test",out _) && session.SetValue("password","fixture-secret",out _),"set required and secret fields");
        Require(!session.SetValue("port","70000",out _) && !session.SetValue("mode","disabled",out _),"enforce range and disabled choices");
        Require(!session.SetValue("check","true",out _),"action is not a persistent value");
        var area = new Rectangle(100,100,1200,600);var view=new UniversalFormView(session);
        view.Click(area,new Point(200,100+5*76+20));
        Require(messages==1 && last?.Kind=="invoke" && last.ActionId=="check","button invokes synchronously once");
        Require(last is not null && !last.Values.ContainsKey("password") && !last.ToJson().Contains("fixture-secret"),"messages omit secrets by default");
        view.Click(area,new Point(200,100+3*76+20));
        Require(session.GetValue("enabled")=="true" && messages==1,"checkbox changes draft without invoking action");
        var before=session.ValuesJson();
        Reject(()=>session.LoadValues("""{"schemaVersion":1,"formId":"server","values":{"host":"changed","port":99999}}"""),"atomic value import");
        Require(session.ValuesJson()==before,"failed import keeps all fields unchanged");
        var values=session.ValuesJson(includeSecrets:true); var copy=new FormSession(form); copy.LoadValues(values);
        using var parsed=JsonDocument.Parse(values);
        Require(parsed.RootElement.GetProperty("values").GetProperty("port").ValueKind==JsonValueKind.Number && copy.GetValue("password")=="fixture-secret","typed values JSON roundtrip");
        Require(!session.ValuesJson().Contains("fixture-secret") && !session.ValuesJson().Contains("check"),"safe export excludes secrets and actions");
        session.Submit(); Require(messages==2 && last?.Kind=="submit","submit and invoke are distinct");
        var masked="";FormRowRenderer.DrawValue(form.Fields[2],"fixture-secret",new(0,0,300,60),false,(_,_,_,_)=>{},(text,_,_,_)=>masked=text,(_,_)=>{});
        Require(!masked.Contains("fixture-secret"),"renderer masks secret values");
        var adapted=new KifuwarabeGo2026.GameOasis.Application.Profiles.GtpEngineGuiOptionSpec("clear","Clear","button","false").ToFormField();
        Require(adapted.Type=="action","legacy GTP definitions adapt to shared forms");
        Require(typeof(FormSession).Assembly.GetReferencedAssemblies().All(a=>!a.Name!.Contains("MonoGame") && !a.Name.Contains("Gtp")),"core has no GUI or protocol dependency");
        Console.WriteLine("PASS: UniversalForms JSON, validation, atomic import, immediate actions, secret masking, GUI input and legacy adapter");
    }
    private static void Require(bool value,string name) { if(!value) throw new Exception("FAIL: "+name); }
    private static void Reject(Action action,string name) { try {action();} catch(Exception e) when(e is FormatException or InvalidOperationException) {return;} throw new Exception("FAIL: "+name); }
}
