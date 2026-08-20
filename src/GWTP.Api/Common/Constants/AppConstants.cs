namespace GWTP.Api.Common.Constants;

public static class AppConstants
{
    public static class Roles
    {
        public const string Operator = "Operator";
        public const string StateAdmin = "StateAdmin";
        public const string StateFinance = "StateFinance";
        public const string SuperAdmin = "SuperAdmin";
    }

    public static class Policies
    {
        public const string OperatorPolicy = "OperatorPolicy";
        public const string StateAdminPolicy = "StateAdminPolicy";
        public const string SuperAdminPolicy = "SuperAdminPolicy";
    }

    public static class ErrorCodes
    {
        public const string ValidationFailed = "VALIDATION_FAILED";
        public const string Unauthorized = "UNAUTHORIZED";
        public const string Forbidden = "FORBIDDEN";
        public const string NotFound = "NOT_FOUND";
        public const string DuplicateRef = "DUPLICATE_REF";
        public const string NinResolutionFailed = "NIN_RESOLUTION_FAILED";
        public const string NoTaxDue = "NO_TAX_DUE";
        public const string AllGatewaysFailed = "ALL_GATEWAYS_FAILED";
    }

    public static class Queues
    {
        public const string BulkPayments = "bulk-payments";
        public const string Receipts = "receipts";
        public const string Notifications = "notifications";
        public const string Default = "default";
    }
}
