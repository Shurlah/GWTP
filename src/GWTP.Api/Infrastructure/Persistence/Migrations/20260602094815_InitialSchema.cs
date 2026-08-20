using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GWTP.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    StateId = table.Column<Guid>(type: "uuid", nullable: true),
                    EntityType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    EntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    PerformedBy = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    OldValues = table.Column<string>(type: "text", nullable: true),
                    NewValues = table.Column<string>(type: "text", nullable: true),
                    IpAddress = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PlayerIdentities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    NIN = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: false),
                    FullName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    StateOfResidence = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ResidencyStatus = table.Column<int>(type: "integer", nullable: false),
                    DateOfBirth = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    PhoneNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    VerificationSource = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    LastVerifiedAt = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerIdentities", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "States",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    StateName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    StateCode = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    ContactName = table.Column<string>(type: "text", nullable: false),
                    ContactEmail = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    ContactPhone = table.Column<string>(type: "text", nullable: false),
                    ContactRole = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    CurrentReceiptSequence = table.Column<long>(type: "bigint", nullable: false),
                    CurrentReceiptYear = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_States", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "NINResolutionFailures",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    StateId = table.Column<Guid>(type: "uuid", nullable: false),
                    NIN = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: false),
                    RequestId = table.Column<Guid>(type: "uuid", nullable: true),
                    BatchId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    AttemptCount = table.Column<int>(type: "integer", nullable: false),
                    LastAttemptAt = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    ReviewNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ResolvedBy = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    ResolvedAt = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NINResolutionFailures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NINResolutionFailures_States_StateId",
                        column: x => x.StateId,
                        principalTable: "States",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Operators",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    StateId = table.Column<Guid>(type: "uuid", nullable: false),
                    OperatorName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Tin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ContactEmail = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    PasswordHash = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    WebhookCallbackUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    MustChangePassword = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Operators", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Operators_States_StateId",
                        column: x => x.StateId,
                        principalTable: "States",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StateBankingConfigs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    StateId = table.Column<Guid>(type: "uuid", nullable: false),
                    IrsName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    BankAccountNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    BankCode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    AccountName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    GovernmentSplitPercent = table.Column<decimal>(type: "numeric(5,2)", nullable: false),
                    PlatformSplitPercent = table.Column<decimal>(type: "numeric(5,2)", nullable: false),
                    PaystackSubAccountCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ValidFrom = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StateBankingConfigs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StateBankingConfigs_States_StateId",
                        column: x => x.StateId,
                        principalTable: "States",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StateIdentityConfigs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    StateId = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ClientId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    ClientSecret = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StateIdentityConfigs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StateIdentityConfigs_States_StateId",
                        column: x => x.StateId,
                        principalTable: "States",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BulkPaymentBatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    StateId = table.Column<Guid>(type: "uuid", nullable: false),
                    OperatorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    TotalRows = table.Column<int>(type: "integer", nullable: false),
                    ValidRows = table.Column<int>(type: "integer", nullable: false),
                    InvalidRows = table.Column<int>(type: "integer", nullable: false),
                    ProcessedRows = table.Column<int>(type: "integer", nullable: false),
                    SuccessRows = table.Column<int>(type: "integer", nullable: false),
                    FailedRows = table.Column<int>(type: "integer", nullable: false),
                    OriginalFileName = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BulkPaymentBatches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BulkPaymentBatches_Operators_OperatorId",
                        column: x => x.OperatorId,
                        principalTable: "Operators",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BulkPaymentBatches_States_StateId",
                        column: x => x.StateId,
                        principalTable: "States",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PaymentRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    StateId = table.Column<Guid>(type: "uuid", nullable: false),
                    OperatorId = table.Column<Guid>(type: "uuid", nullable: false),
                    OperatorRef = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NIN = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: false),
                    WinnerEmail = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    WinnerAccountNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    WinnerBankCode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    GrossWinnings = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    DeductibleStake = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    LossesIncurred = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    NetWinnings = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TaxRate = table.Column<decimal>(type: "numeric(5,4)", nullable: false),
                    WithholdingTaxAmount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    WinnerNetPayout = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    GovernmentShare = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    PlatformShare = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    GameType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    GatewayUsed = table.Column<int>(type: "integer", nullable: true),
                    GatewayReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    BulkBatchId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentRequests_Operators_OperatorId",
                        column: x => x.OperatorId,
                        principalTable: "Operators",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentRequests_States_StateId",
                        column: x => x.StateId,
                        principalTable: "States",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BulkPaymentRows",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    BatchId = table.Column<Guid>(type: "uuid", nullable: false),
                    StateId = table.Column<Guid>(type: "uuid", nullable: false),
                    RowNumber = table.Column<int>(type: "integer", nullable: false),
                    NIN = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: false),
                    OperatorRef = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    GrossWinnings = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    DeductibleStake = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    LossesIncurred = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    AccountNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    BankCode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    ErrorMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    RequestId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BulkPaymentRows", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BulkPaymentRows_BulkPaymentBatches_BatchId",
                        column: x => x.BatchId,
                        principalTable: "BulkPaymentBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TaxReceipts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    StateId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReceiptNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    WinnerName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    NINMasked = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    WinnerEmail = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    GrossWinnings = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    WithholdingTax = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    NetPayout = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TaxAuthorityName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    OperatorName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ReceiptFileUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    EmailSent = table.Column<bool>(type: "boolean", nullable: false),
                    IssuedAt = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaxReceipts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TaxReceipts_PaymentRequests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "PaymentRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaxReceipts_States_StateId",
                        column: x => x.StateId,
                        principalTable: "States",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_EntityType_EntityId",
                table: "AuditLogs",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_StateId_CreatedAt",
                table: "AuditLogs",
                columns: new[] { "StateId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_BulkPaymentBatches_OperatorId",
                table: "BulkPaymentBatches",
                column: "OperatorId");

            migrationBuilder.CreateIndex(
                name: "IX_BulkPaymentBatches_StateId_CreatedAt",
                table: "BulkPaymentBatches",
                columns: new[] { "StateId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_BulkPaymentRows_BatchId_Status",
                table: "BulkPaymentRows",
                columns: new[] { "BatchId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_NINResolutionFailures_StateId_CreatedAt",
                table: "NINResolutionFailures",
                columns: new[] { "StateId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_NINResolutionFailures_StateId_Status",
                table: "NINResolutionFailures",
                columns: new[] { "StateId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Operators_StateId_ContactEmail",
                table: "Operators",
                columns: new[] { "StateId", "ContactEmail" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRequests_OperatorId_OperatorRef",
                table: "PaymentRequests",
                columns: new[] { "OperatorId", "OperatorRef" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRequests_StateId_CreatedAt",
                table: "PaymentRequests",
                columns: new[] { "StateId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRequests_Status",
                table: "PaymentRequests",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerIdentities_NIN",
                table: "PlayerIdentities",
                column: "NIN",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StateBankingConfigs_StateId_IsActive",
                table: "StateBankingConfigs",
                columns: new[] { "StateId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_StateIdentityConfigs_StateId_IsActive",
                table: "StateIdentityConfigs",
                columns: new[] { "StateId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_States_ContactEmail",
                table: "States",
                column: "ContactEmail",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_States_StateCode",
                table: "States",
                column: "StateCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TaxReceipts_ReceiptNumber",
                table: "TaxReceipts",
                column: "ReceiptNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TaxReceipts_RequestId",
                table: "TaxReceipts",
                column: "RequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TaxReceipts_StateId_IssuedAt",
                table: "TaxReceipts",
                columns: new[] { "StateId", "IssuedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuditLogs");

            migrationBuilder.DropTable(
                name: "BulkPaymentRows");

            migrationBuilder.DropTable(
                name: "NINResolutionFailures");

            migrationBuilder.DropTable(
                name: "PlayerIdentities");

            migrationBuilder.DropTable(
                name: "StateBankingConfigs");

            migrationBuilder.DropTable(
                name: "StateIdentityConfigs");

            migrationBuilder.DropTable(
                name: "TaxReceipts");

            migrationBuilder.DropTable(
                name: "BulkPaymentBatches");

            migrationBuilder.DropTable(
                name: "PaymentRequests");

            migrationBuilder.DropTable(
                name: "Operators");

            migrationBuilder.DropTable(
                name: "States");
        }
    }
}
