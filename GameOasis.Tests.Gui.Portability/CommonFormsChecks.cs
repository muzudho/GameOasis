namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using global::GameOasis.Shared.UniversalForms;
using global::GameOasis.Shared.Gui.UniversalForms;
using Microsoft.Xna.Framework;
using OasisGo.Connectors.Cgos.Application;

internal static class CommonFormsChecks
{
    public static void Run()
    {
        var go=OasisGo.Connectors.Cgos.Application.UniversalForms.CgosDestinationForm.Definition;
        var custom=go with { Id="custom-server", Fields=go.Fields.Append(new FormField("Password","PASSWORD","string",Secret:true)).ToArray() };
        Require(go.Fields.Count==7 && custom.Fields.Count==8,"load connector-owned embedded schemas");
        foreach(var form in new[]{go,custom})
        {
            Require(form.Field("Host").Required && form.Field("Port").Type=="integer","same host/port contract");
            FormEditorLayout Layout(int i)=>new(new Rectangle(0,i*75,200,40),new Rectangle(220,i*75,600,40));
            for(var i=0;i<form.Fields.Count;i++)
                Require(UniversalFormEditor.Hit(form,Layout,new Point(250,i*75+20))==i,"same generated editor hit testing for each game");
            Require(UniversalFormEditor.Hit(form,Layout,new Point(-50,-50)) is null,"outside click does not edit");
            var values=form.Fields.Select(f=>f.Id switch {"Host"=>"example.test","Port"=>"4081","ConnectTimeoutSeconds"=>"30","ResponseTimeoutSeconds"=>"120","Password"=>"fixture-secret",_=>"fixture"}).ToArray();
            var draft=new FormDraft(form,values);Require(draft.Validate() is null,"valid connector draft");
            var port=form.Fields.ToList().FindIndex(f=>f.Id=="Port");draft.Values[port]="";Require(draft.Validate() is not null,"raw empty numeric input stays editable but cannot save");
            draft.Values[port]="70000";Require(draft.Validate() is not null,"reject invalid ports through common schema");
            draft.Values[port]="4081";
            using var doc=JsonDocument.Parse(draft.ToSession().ValuesJson());
            Require(doc.RootElement.GetProperty("values").GetProperty("Port").ValueKind==JsonValueKind.Number,"both connectors export typed values");
            Require(!draft.ToSession().ValuesJson().Contains("fixture-secret"),"secret is excluded from exported snapshot");
        }
        Require(custom.Field("Password").Secret,"custom secret field is declared secret");
        Require(global::KifuwarabeGo2026.GameOasis.Gui.UniversalForms.EntryRegistrationForm.Definition.Field("ClientIdentityPassword").Secret,"entry password shares masking metadata");
        Require(OasisGo.Connectors.Cgos.Gui.UniversalForms.CgosCredentialsForm.Definition.Field("Password").Secret,"CGOS credentials share masking metadata");
        var engine=global::KifuwarabeGo2026.GameOasis.Application.UniversalForms.EngineRegistrationForm.Definition;
        Require(engine.Fields.Take(4).Select(f=>f.Id).SequenceEqual(new[]{"DisplayName","ExecutablePath","WorkingDirectory","Arguments"}),"neutral engine registration has no protocol options");
        Require(global::KifuwarabeGo2026.GameOasis.Gui.UniversalForms.ApplicationSettingsForm.Definition.Fields.All(f=>f.Type=="file"),"only game-neutral application paths are migrated");
        Require(FormFields.Display(custom.Field("Password"),"fixture-secret").All(c=>c=='●'),"common field masks password");
        Require(FormFields.Display(custom.Field("Password"),"fixture-secret",true)=="fixture-secret","explicit reveal still works");
        Console.WriteLine("PASS: cross-game destination schemas, shared editor, typed drafts, secret metadata and legacy persistence");
    }
    private static void Require(bool condition,string label) {if(!condition)throw new Exception("FAIL: "+label);}
}
