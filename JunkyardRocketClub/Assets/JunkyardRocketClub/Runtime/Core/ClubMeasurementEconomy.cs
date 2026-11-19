using System;
using System.Linq;

namespace JunkyardRocketClub
{
    public sealed partial class ClubProgress
    {
        // A measured personal flight can recover only its paid base fee.
        // Replacement hardware, propellant and consumables are never reimbursed.
        int MeasurementPay(FlightReport report)=>HasPermanentWallet&&!report.supportFlight&&report.inventoryCharged&&
            ValidEconomyFlight(report)&&report.DetachedCount==0&&string.IsNullOrEmpty(report.failure)?
            Math.Min(ClubEconomyRules.Active.flightCoins,Math.Max(0,report.materials?.operating??0)):0;

        static int PaidContractMeasurements(ClubContract state)=>Math.Clamp(state.measurementCoins,0,
            Math.Max(0,state.progress)*ClubEconomyRules.Active.flightCoins);

        static void RecordContractMeasurement(ClubContract state,FlightReport report,bool reset)
        {
            int paid=Math.Clamp(report.economyReward?.grant??0,0,ClubEconomyRules.Active.flightCoins);
            state.measurementCoins=(reset?0:PaidContractMeasurements(state))+paid;
        }

        int ContractBonus(ClubContractRule rule,ClubContract state=null)
        {
            if(rule==null)return 0;
            int budget=data.completedContractKinds.Contains(rule.id)?rule.repeatCoins:rule.coins;
            state??=SelectedContract?.kind==rule.id?SelectedContract:data.contracts.FirstOrDefault(c=>c.kind==rule.id);
            int progress=Math.Clamp(state?.progress??0,0,rule.flights);
            int paid=state==null?0:PaidContractMeasurements(state);
            // Until completion, display the bonus after the remaining valid
            // flights. Legacy partial jobs have no paid measurements to deduct.
            return Math.Max(0,budget-paid-(rule.flights-progress)*ClubEconomyRules.Active.flightCoins);
        }
    }
}
