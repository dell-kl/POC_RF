using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace RentCar.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddVehicles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "VehiculoId",
                table: "Reservas",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "Vehiculos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Placa = table.Column<string>(type: "TEXT", maxLength: 12, nullable: true, collation: "NOCASE"),
                    Marca = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    Modelo = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    Color = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    Anio = table.Column<int>(type: "INTEGER", nullable: true),
                    PrecioPorDiaCentavos = table.Column<long>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vehiculos", x => x.Id);
                    table.CheckConstraint("CK_Vehiculos_Anio", "\"Anio\" IS NULL OR \"Anio\" BETWEEN 1886 AND 2100");
                    table.CheckConstraint("CK_Vehiculos_Precio", "\"PrecioPorDiaCentavos\" IS NULL OR \"PrecioPorDiaCentavos\" > 0");
                });

            migrationBuilder.InsertData(
                table: "Vehiculos",
                columns: new[] { "Id", "Anio", "Color", "Marca", "Modelo", "Placa", "PrecioPorDiaCentavos" },
                values: new object[,]
                {
                    { 1, 2024, "Blanco", "Toyota", "Corolla", "LAB001", 15000000L },
                    { 2, 2023, "Gris", "Renault", "Logan", "LAB002", 11000000L },
                    { 3, 2024, "Negro", "Chevrolet", "Onix", "LAB003", 13000000L },
                    { 4, 2022, "Rojo", "Kia", "Picanto", "LAB004", 9500000L },
                    { 5, 2024, "Azul", "Mazda", "3", "LAB005", 17000000L },
                    { 6, 2023, "Plata", "Nissan", "Versa", "LAB006", 14000000L },
                    { 7, 2022, "Blanco", "Hyundai", "Accent", "LAB007", 12000000L },
                    { 8, 2024, "Rojo", "Suzuki", "Swift", "LAB008", 12500000L },
                    { 9, 2023, "Gris", "Volkswagen", "Polo", "LAB009", 14500000L },
                    { 10, 2024, "Azul", "Ford", "Escape", "LAB010", 21000000L }
                });

            // Asociar el seed histórico y conservar cada descripción adicional sin inventar metadatos.
            migrationBuilder.Sql("""
                UPDATE "Reservas"
                SET "VehiculoId" = (
                    SELECT "Id" FROM "Vehiculos"
                    WHERE "Reservas"."Vehiculo" = printf('Vehículo de prueba %02d', "Vehiculos"."Id")
                )
                WHERE "Vehiculo" IN (
                    SELECT printf('Vehículo de prueba %02d', "Id") FROM "Vehiculos"
                );

                INSERT INTO "Vehiculos" ("Modelo")
                SELECT DISTINCT "Vehiculo" FROM "Reservas" WHERE "VehiculoId" = 0
                ORDER BY "Vehiculo";

                UPDATE "Reservas"
                SET "VehiculoId" = (
                    SELECT "Id" FROM "Vehiculos"
                    WHERE "Vehiculos"."Id" > 10 AND "Vehiculos"."Modelo" = "Reservas"."Vehiculo"
                )
                WHERE "VehiculoId" = 0;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Reservas_VehiculoId",
                table: "Reservas",
                column: "VehiculoId");

            migrationBuilder.CreateIndex(
                name: "IX_Vehiculos_Placa",
                table: "Vehiculos",
                column: "Placa",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Reservas_Vehiculos_VehiculoId",
                table: "Reservas",
                column: "VehiculoId",
                principalTable: "Vehiculos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Reservas_Vehiculos_VehiculoId",
                table: "Reservas");

            migrationBuilder.DropTable(
                name: "Vehiculos");

            migrationBuilder.DropIndex(
                name: "IX_Reservas_VehiculoId",
                table: "Reservas");

            migrationBuilder.DropColumn(
                name: "VehiculoId",
                table: "Reservas");
        }
    }
}
