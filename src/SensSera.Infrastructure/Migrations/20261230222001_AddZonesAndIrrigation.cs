using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SensSera.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddZonesAndIrrigation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Zones",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    GreenhouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PlantType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    SoilDeviceId = table.Column<Guid>(type: "uuid", nullable: false),
                    NodeId = table.Column<Guid>(type: "uuid", nullable: false),
                    PumpChannel = table.Column<int>(type: "integer", nullable: false),
                    PumpMlPerSecond = table.Column<double>(type: "double precision", nullable: false),
                    MinMoisture = table.Column<double>(type: "double precision", nullable: false),
                    MaxMoisture = table.Column<double>(type: "double precision", nullable: false),
                    MaxPulseSeconds = table.Column<int>(type: "integer", nullable: false),
                    MinIntervalMinutes = table.Column<int>(type: "integer", nullable: false),
                    MaxDailyWaterings = table.Column<int>(type: "integer", nullable: false),
                    ControlMode = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Zones", x => x.Id);
                    table.CheckConstraint("CK_Zones_Limits", "\"MaxPulseSeconds\" > 0 AND \"MinIntervalMinutes\" >= 0 AND \"MaxDailyWaterings\" > 0 AND \"PumpMlPerSecond\" >= 0");
                    table.CheckConstraint("CK_Zones_MoistureBand", "\"MinMoisture\" >= 0 AND \"MaxMoisture\" <= 100 AND \"MinMoisture\" < \"MaxMoisture\"");
                    table.CheckConstraint("CK_Zones_PumpChannel", "\"PumpChannel\" BETWEEN 1 AND 4");
                    table.ForeignKey(
                        name: "FK_Zones_Devices_SoilDeviceId",
                        column: x => x.SoilDeviceId,
                        principalTable: "Devices",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Zones_Greenhouses_GreenhouseId",
                        column: x => x.GreenhouseId,
                        principalTable: "Greenhouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Zones_Nodes_NodeId",
                        column: x => x.NodeId,
                        principalTable: "Nodes",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "IrrigationDecisions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ZoneId = table.Column<Guid>(type: "uuid", nullable: false),
                    Source = table.Column<int>(type: "integer", nullable: false),
                    Action = table.Column<int>(type: "integer", nullable: false),
                    RequestedSeconds = table.Column<int>(type: "integer", nullable: false),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Confidence = table.Column<double>(type: "double precision", nullable: true),
                    PolicyResult = table.Column<int>(type: "integer", nullable: false),
                    PolicyReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    ApprovedSeconds = table.Column<int>(type: "integer", nullable: false),
                    Model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LatencyMs = table.Column<int>(type: "integer", nullable: true),
                    ToolCallsJson = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IrrigationDecisions", x => x.Id);
                    table.CheckConstraint("CK_IrrigationDecisions_Seconds", "\"RequestedSeconds\" >= 0 AND \"ApprovedSeconds\" >= 0");
                    table.ForeignKey(
                        name: "FK_IrrigationDecisions_Zones_ZoneId",
                        column: x => x.ZoneId,
                        principalTable: "Zones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "IrrigationCommands",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    DecisionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ZoneId = table.Column<Guid>(type: "uuid", nullable: false),
                    NodeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Seconds = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IrrigationCommands", x => x.Id);
                    table.CheckConstraint("CK_IrrigationCommands_Seconds", "\"Seconds\" > 0");
                    table.ForeignKey(
                        name: "FK_IrrigationCommands_IrrigationDecisions_DecisionId",
                        column: x => x.DecisionId,
                        principalTable: "IrrigationDecisions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_IrrigationCommands_Nodes_NodeId",
                        column: x => x.NodeId,
                        principalTable: "Nodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_IrrigationCommands_Zones_ZoneId",
                        column: x => x.ZoneId,
                        principalTable: "Zones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "IrrigationEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ZoneId = table.Column<Guid>(type: "uuid", nullable: false),
                    CommandId = table.Column<Guid>(type: "uuid", nullable: true),
                    StartedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DurationMs = table.Column<int>(type: "integer", nullable: false),
                    WaterMl = table.Column<double>(type: "double precision", nullable: false),
                    Trigger = table.Column<int>(type: "integer", nullable: false),
                    Result = table.Column<int>(type: "integer", nullable: false),
                    MoistureBefore = table.Column<double>(type: "double precision", nullable: true),
                    MoistureAfter = table.Column<double>(type: "double precision", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IrrigationEvents", x => x.Id);
                    table.CheckConstraint("CK_IrrigationEvents_Amounts", "\"DurationMs\" >= 0 AND \"WaterMl\" >= 0");
                    table.ForeignKey(
                        name: "FK_IrrigationEvents_IrrigationCommands_CommandId",
                        column: x => x.CommandId,
                        principalTable: "IrrigationCommands",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_IrrigationEvents_Zones_ZoneId",
                        column: x => x.ZoneId,
                        principalTable: "Zones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IrrigationCommands_DecisionId",
                table: "IrrigationCommands",
                column: "DecisionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IrrigationCommands_NodeId_Status",
                table: "IrrigationCommands",
                columns: new[] { "NodeId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_IrrigationCommands_ZoneId",
                table: "IrrigationCommands",
                column: "ZoneId");

            migrationBuilder.CreateIndex(
                name: "IX_IrrigationDecisions_ZoneId_CreatedAt",
                table: "IrrigationDecisions",
                columns: new[] { "ZoneId", "CreatedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_IrrigationEvents_CommandId",
                table: "IrrigationEvents",
                column: "CommandId");

            migrationBuilder.CreateIndex(
                name: "IX_IrrigationEvents_ZoneId_StartedAt",
                table: "IrrigationEvents",
                columns: new[] { "ZoneId", "StartedAt" },
                unique: true,
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Zones_GreenhouseId_Name",
                table: "Zones",
                columns: new[] { "GreenhouseId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Zones_NodeId_PumpChannel",
                table: "Zones",
                columns: new[] { "NodeId", "PumpChannel" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Zones_SoilDeviceId",
                table: "Zones",
                column: "SoilDeviceId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IrrigationEvents");

            migrationBuilder.DropTable(
                name: "IrrigationCommands");

            migrationBuilder.DropTable(
                name: "IrrigationDecisions");

            migrationBuilder.DropTable(
                name: "Zones");
        }
    }
}
