#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub.Editor
{
    public static partial class MaterialEconomyValidation
    {
        static void SuppliesRules()
        {
            var result=new Result();string temp=Path.Combine(Path.GetTempPath(),"jrc-supply-rules-"+Guid.NewGuid().ToString("N"));GameObject host=null;
            void Check(bool yes,string message){if(!yes)throw new Exception(message);result.checks.Add(message);}
            try
            {
                Directory.CreateDirectory(temp);host=new GameObject("Launch supply fixture");var catalog=host.AddComponent<HeightPartCatalog>().Load(Array.Empty<RocketPartDefinition>());
                var source=JsonUtility.FromJson<FlightEvidence>(File.ReadAllText(Path.GetFullPath("../Design/EconomyAudit20261108/flight-validation.json"))).flights[0];
                ClubProgress Wallet(string name)=>new ClubProgress(Path.Combine(temp,"height-"+name+".json"),true);
                FlightReport Flight(string gas="air",float pressure=48,float fill=.3f)
                {
                    var f=JsonUtility.FromJson<FlightReport>(JsonUtility.ToJson(source));f.flightId=Guid.NewGuid().ToString("N");f.physicsVersion=FlightReport.CurrentPhysicsVersion;f.inventoryCharged=false;f.economyReward=null;
                    f.materials.gasId=f.design.gasId=gas;f.materials.pressure=f.design.preparedPressure=pressure;f.materials.fill=f.design.fill=fill;return f;
                }
                void Approve(ClubProgress w,FlightReport f)
                {var q=w.QuoteMaterials(f.materials);f.approvedMaterialCost=q.materials;f.approvedPropellantCost=q.propellant;f.approvedPropellantKey=q.propellantKey;f.approvedConsumableValue=q.consumableValue;}
                var w=Wallet("quotes");var air=Flight();var q=w.QuoteMaterials(air.materials);
                Check(q.Total==1&&q.propellant==0&&!q.NeedsConfirmation&&w.data.coins==35,"Starter air/water keeps one operating coin with no extra propellant cost");
                var helium=Flight("helium");q=w.QuoteMaterials(helium.materials);Check(q.specialGas==1&&q.compression==0&&q.Total==2&&q.NeedsConfirmation,"Half-litre reference helium fill costs one plus one operating coin");
                var nitrogen=Flight("nitrogen");Check(w.QuoteMaterials(nitrogen.materials).specialGas==1,"Near-baseline nitrogen is priced at one coin per reference fill");
                var high=Flight(pressure:160);Check(w.QuoteMaterials(high.materials).compression==2,"High-pressure reference air has two coins of actual charging work");
                var multi=Flight("helium");multi.materials.items.Add(new ClubMaterialItem{id="second-bottle",definitionId="B02"});
                Check(w.QuoteMaterials(multi.materials).specialGas==2&&w.QuoteMaterials(multi.materials).compression==1,"Gas and charging prices aggregate all filled bottles before rounding");
                multi.materials.gasId="air";Check(w.QuoteMaterials(multi.materials).propellant==1,"Multiple low-pressure bottles cannot each claim a separate free charging allowance");
                var wet=Flight("helium",fill:.6f);Check(w.QuoteMaterials(wet.materials).ambientGasLitres<q.ambientGasLitres,"More liquid reduces actual gas space and charge");
                Check(!w.BeginMaterialFlight(helium,out _)&&w.data.coins==35&&w.data.pendingMaterials==null,"Unapproved paid gas cannot launch or silently spend coins");
                Approve(w,helium);helium.materials.pressure=56;Check(!w.BeginMaterialFlight(helium,out _)&&w.data.coins==35,"A changed pressure needs renewed approval even if its rounded price is unchanged");
                helium.materials.pressure=48;Approve(w,helium);Check(w.BeginMaterialFlight(helium,out _)&&w.data.coins==33,"Takeoff atomically charges propellant with operating and physical inventory");
                Check(!w.BeginMaterialFlight(helium,out _)&&w.data.coins==33,"Duplicate takeoff cannot buy a second gas fill");
                foreach(var item in helium.materials.items)item.state=MaterialReturn.Recovered;
                w.SettleEconomy(helium,catalog);Check(w.data.coins==34&&w.StockCount("B02")==1&&helium.materials.propellant==1,"Measured return offsets only the operating fee, retaining discharged propellant cost");
                Check(w.SettleEconomy(helium,catalog)==0&&w.data.coins==34,"Repeated settlement cannot refund or duplicate supply money");
                var bad=Flight("helium",pressure:float.NaN);Check(!w.QuoteMaterials(bad.materials).validSupplies&&!w.BeginMaterialFlight(bad,out _),"Nonfinite supply settings cannot affect the wallet");
                var broke=Wallet("broke");broke.data.coins=0;broke.data.stock.Clear();Check(broke.SupportTarget==18&&broke.CanStartSupport,"Basic restart still funds all materials and two air/water flights at eighteen coins");
                Check(broke.BeginSupport(HeightWorkshop.SupportDesign(catalog))&&broke.QuoteMaterials(Flight().materials).Total==0,"Fixed sponsored air supply remains independent of a bankrupt player's cash");
                var temporary=Wallet("match");temporary.IsolateEconomy();Check(temporary.QuoteMaterials(Flight("helium",160).materials).Total==0,"Competition budgets do not debit the personal supply wallet");
                string blocked=Path.Combine(temp,"blocked");Directory.CreateDirectory(blocked);var unwritable=new ClubProgress(blocked,true);var f=Flight("helium");Approve(unwritable,f);
                Check(!unwritable.BeginMaterialFlight(f,out _)&&unwritable.data.coins==35&&unwritable.StockCount("B02")==1,"An unwritable save rolls back gas, operating fee, and inventory together");
                var material=Wallet("consumables");Check(material.BuyMaterial("R04",2),"A fibre wrap is bought as physical stock, not a permanent effect");
                FlightReport WithItem(string id)
                {var report=Flight();report.materials.items.Add(new ClubMaterialItem{id="test-consumable",definitionId=id,parentId="root"});return report;}
                for(int i=0;i<2;i++)
                {
                    var wrapped=WithItem("R04");var quote=material.QuoteMaterials(wrapped.materials);
                    Check(quote.materials==0&&quote.consumableValue==2&&quote.NeedsConfirmation,"Already-stocked fibre wrap still requires explicit consumption approval");
                    Check(!material.BeginMaterialFlight(wrapped,out _),"An unapproved owned consumable is never silently spent");
                    Approve(material,wrapped);Check(material.BeginMaterialFlight(wrapped,out _),"An approved physical wrap checks out once");
                    foreach(var item in wrapped.materials.items)item.state=MaterialReturn.Recovered;
                    material.SettleEconomy(wrapped,catalog);
                    Check(material.StockCount("R04")==1-i&&wrapped.MaterialConsumedCount==1&&wrapped.MaterialLostCount==0,"Fibre consumption is separate from damage and never returns used wrap stock");
                    material.SettleEconomy(wrapped,catalog);Check(material.StockCount("R04")==1-i,"Reopening a wrap receipt cannot duplicate or refund a consumable");
                }
                material=new ClubProgress(material.SavePath,true);Check(material.StockCount("R04")==0,"Reload does not refill exhausted consumables");
                var crash=Wallet("consumable-crash");crash.BuyMaterial("R04",1);var interrupted=WithItem("R04");Approve(crash,interrupted);Check(crash.BeginMaterialFlight(interrupted,out _),"Interrupted flight checks out owned wrap");
                foreach(var item in interrupted.materials.items)item.state=MaterialReturn.Recovered;crash.RememberMaterialReturns(interrupted);crash=new ClubProgress(crash.SavePath,true);
                Check(crash.StockCount("R04")==0&&crash.StockCount("B02")==1,"Interrupted-flight recovery returns durable hardware and does not resurrect a used wrap");
                var pad=Wallet("pad");pad.BuyMaterial("U08",1);var unused=WithItem("U08");Approve(pad,unused);Check(pad.BeginMaterialFlight(unused,out _),"Pad checkout succeeds after consumption disclosure");
                foreach(var item in unused.materials.items)item.state=MaterialReturn.Recovered;pad.SettleEconomy(unused,catalog);
                Check(pad.StockCount("U08")==1,"An untriggered pad remains reusable after recovery");
                var used=WithItem("U08");Approve(pad,used);Check(pad.BeginMaterialFlight(used,out _),"A reusable untriggered pad can be installed again");
                foreach(var item in used.materials.items)item.state=MaterialReturn.Recovered;used.materials.items.Last().state=MaterialReturn.Consumed;pad.SettleEconomy(used,catalog);
                Check(pad.StockCount("U08")==0&&used.MaterialLostCount==0,"An activated pad is consumed once without inventing a structural loss");
                Check(Mathf.Abs(unused.RecoveredDryMass-used.RecoveredDryMass)<.000001f,"Normal consumption does not subtract the mass of equipment physically brought back from heavy-recovery credit");
                var duplicate=new[]{new BuildNode{instanceId="pad-one",definitionId="U08",socket="body"},new BuildNode{instanceId="pad-two",definitionId="U08",socket="body"}};
                Check(!HeightBuildGraph.Validate(duplicate,catalog.First(p=>p.id=="B02"),catalog,out _),"Crush pads cannot stack into unlimited impact protection");
                result.passed=true;
            }
            catch(Exception e){result.error=e.ToString();Debug.LogException(e);}
            finally
            {if(host)UnityEngine.Object.DestroyImmediate(host);Directory.CreateDirectory(Folder);File.WriteAllText(Path.Combine(Folder,"supply-rules.json"),JsonUtility.ToJson(result,true));if(Directory.Exists(temp))Directory.Delete(temp,true);}
        }
    }
}
#endif
