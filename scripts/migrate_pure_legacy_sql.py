"""Copy a database created by HRM_Database.sql into a new WinForms catalog."""

import argparse
from pathlib import Path
import re
import subprocess
import sys


ROOT = Path(__file__).resolve().parents[1]


def database_name(value):
    if not re.fullmatch(r"[A-Za-z][A-Za-z0-9_]{0,127}", value):
        raise argparse.ArgumentTypeError("Use a SQL database name with letters, digits and underscores.")
    return value


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--server", required=True, help="SQL Server instance with Windows authentication")
    parser.add_argument("--source", required=True, type=database_name)
    parser.add_argument("--target", required=True, type=database_name, help="New, unused database name")
    parser.add_argument("--dotnet", default="dotnet")
    args = parser.parse_args()

    if args.source.casefold() == args.target.casefold():
        parser.error("The source and target must be different databases.")
    if not re.fullmatch(r"[A-Za-z0-9_.\\,:()-]+", args.server):
        parser.error("Use a SQL Server hostname or a named instance.")

    def sqlcmd(database, *options):
        subprocess.run(
            ["sqlcmd", "-S", args.server, "-d", database, "-E", "-C", "-I", "-b", *options],
            cwd=ROOT,
            check=True,
        )

    sqlcmd(args.source, "-Q", (
        "SET NOCOUNT ON; "
        "IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NOT NULL "
        "OR COL_LENGTH(N'dbo.HieuSuatNhanVien', N'KetQuaCongViec') IS NULL "
        "THROW 51000, 'Expected a database created from HRM_Database.sql.', 1;"
    ))
    # CREATE DATABASE fails if the name already exists. Only this invocation's
    # newly created catalog can reach the copy stage.
    sqlcmd("master", "-Q", (
        f"DECLARE @collation sysname=(SELECT collation_name FROM sys.databases WHERE name=N'{args.source}'); "
        "IF @collation IS NULL OR @collation COLLATE Latin1_General_100_BIN2 LIKE N'%[^A-Za-z0-9_]%' "
        "THROW 51000, 'Cannot determine the source collation.', 1; "
        f"DECLARE @create nvarchar(512)=N'CREATE DATABASE [{args.target}] COLLATE '+@collation; "
        "EXEC sys.sp_executesql @create;"
    ))
    connection = (
        f"Server={args.server};Database={args.target};"
        "Trusted_Connection=True;TrustServerCertificate=True"
    )
    try:
        sqlcmd(
            args.target, "-Q",
            f"EXEC sys.sp_addextendedproperty @name=N'HRM_PureLegacyImport', @value=N'{args.source}';",
        )
        subprocess.run(
            [
                args.dotnet, "tool", "run", "dotnet-ef", "--", "database", "update",
                "--project", "db/src/HRM.DAL", "--startup-project", "db/src/HRM.DAL",
                "--connection", connection,
            ],
            cwd=ROOT,
            check=True,
        )
        sqlcmd(
            args.target, "-i", str(ROOT / "scripts" / "copy_pure_legacy_sql.sql"),
            "-v", f"LegacyDatabase={args.source}",
        )
    except (OSError, subprocess.CalledProcessError):
        print(
            f"Upgrade failed. Keep applications connected to their current database. "
            f"The new catalog {args.target} remains available for diagnosis.",
            file=sys.stderr,
        )
        raise
    print(f"Verified Windows schema and legacy row copy in {args.target}.")


if __name__ == "__main__":
    try:
        main()
    except (OSError, subprocess.CalledProcessError):
        sys.exit(1)
