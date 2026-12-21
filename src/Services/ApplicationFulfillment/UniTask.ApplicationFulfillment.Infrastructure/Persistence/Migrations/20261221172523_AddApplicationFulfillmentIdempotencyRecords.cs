using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniTask.ApplicationFulfillment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddApplicationFulfillmentIdempotencyRecords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "IdempotencyRecords",
                schema: "applicationfulfillment",
                columns: table => new
                {
                    Key = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: false),
                    RequestHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    StatusCode = table.Column<int>(type: "int", nullable: false),
                    ResponseBody = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdempotencyRecords", x => x.Key);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IdempotencyRecords",
                schema: "applicationfulfillment");
        }
    }
}
