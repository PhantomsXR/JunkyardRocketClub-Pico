namespace XRObserver
{
    public static class ObserverCompatibility
    {
        public const string ProtocolMismatch = "protocol_mismatch";
        public const string ApplicationMismatch = "application_mismatch";
        public const string ContentMismatch = "content_mismatch";
        public const string CalibrationRequired = "calibration_required";
        public const string CalibrationMismatch = "calibration_mismatch";

        internal static string Content(string applicationId, string signature, ObserverVisualCatalog catalog)
        {
            if (applicationId != catalog.applicationId) return ApplicationMismatch;
            return signature == catalog.Signature ? null : ContentMismatch;
        }

        // Both endpoints run the same rule. Legacy MR peers have no fingerprint.
        internal static string Calibration(ObserverReferenceIdentity host, ObserverReferenceIdentity viewer)
        {
            if (!host.IsCalibrated && !viewer.IsCalibrated) return null;
            if (!host.IsCalibrated || !viewer.IsCalibrated) return CalibrationRequired;
            return host.Matches(viewer) ? null : CalibrationMismatch;
        }

        internal static string Describe(string code)
        {
            switch (code)
            {
                case ProtocolMismatch: return "Observer protocol version does not match";
                case ApplicationMismatch:
                case ContentMismatch: return "Observer project or content revision does not match";
                case CalibrationRequired: return "Observer peer requires matching reference calibration support";
                case CalibrationMismatch: return "Observer physical reference calibration does not match";
                default: return null;
            }
        }
    }
}
