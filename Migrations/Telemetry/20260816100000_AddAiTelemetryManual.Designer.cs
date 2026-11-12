using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace store_app_apis.Migrations.Telemetry
{
    [DbContext(typeof(store_app_apis.Repos.StoreAppContext))]
    [Migration("20260816100000_AddAiTelemetryManual")]
    partial class AddAiTelemetryManual
    {
        protected override void BuildTargetModel(ModelBuilder modelBuilder)
        {
            // Manual migration - no model snapshot provided.
        }
    }
}
