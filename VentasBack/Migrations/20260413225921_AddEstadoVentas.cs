using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace VentasBack.Migrations
{
    /// <inheritdoc />
    public partial class AddEstadoVentas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "estado_ventas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_estado_ventas", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ventas_estado_venta_id",
                table: "ventas",
                column: "estado_venta_id");

            migrationBuilder.AddForeignKey(
                name: "FK_ventas_estado_ventas_estado_venta_id",
                table: "ventas",
                column: "estado_venta_id",
                principalTable: "estado_ventas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ventas_estado_ventas_estado_venta_id",
                table: "ventas");

            migrationBuilder.DropTable(
                name: "estado_ventas");

            migrationBuilder.DropIndex(
                name: "IX_ventas_estado_venta_id",
                table: "ventas");
        }
    }
}
