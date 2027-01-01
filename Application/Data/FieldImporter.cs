using Microsoft.Data.Sqlite;
using System;
using System.Collections.Generic;
using System.IO;

namespace AgGrade.Data
{
    /// <summary>
    /// Imports an .agfield file from AgGrade Designer and creates a field database
    /// </summary>
    public class FieldImporter
    {
        // The database has this added to its name until it is complete, so an import that fails does not leave a field behind
        private const string INCOMPLETE_EXTENSION = ".importing";

        private readonly Action<string>? Progress;

        public FieldImporter
            (
            Action<string>? Progress = null
            )
        {
            this.Progress = Progress;
        }

        /// <summary>
        /// Imports a file. The field gets its own folder with the database and a copy of the file.
        /// Never replaces a field, because its database holds the work that has been done
        /// </summary>
        /// <param name="FileName">Path and name of file to import</param>
        /// <param name="FieldDataFolder">Path to folder that contains fields</param>
        /// <returns>Contents of the file</returns>
        public AgFieldData Import
            (
            string FileName,
            string FieldDataFolder
            )
        {
            string FieldName = Path.GetFileNameWithoutExtension(FileName);
            string FieldFolder = Path.Combine(FieldDataFolder, FieldName);
            string DbFile = Path.Combine(FieldFolder, FieldName + ".db");

            // a folder with more than one database is not shown as a field
            if (Directory.Exists(FieldFolder) && (Directory.GetFiles(FieldFolder, "*.db").Length > 0))
                throw new InvalidOperationException("There is already a field called " + FieldName + ". Rename the file to import it as a new field.");

            Progress?.Invoke("Loading " + Path.GetFileName(FileName) + "...");
            AgFieldData Data = new AgFieldLoader().Load(FileName);

            Progress?.Invoke("Creating field...");
            Directory.CreateDirectory(FieldFolder);
            string IncompleteFile = DbFile + INCOMPLETE_EXTENSION;
            try
            {
                WriteDatabase(Data, IncompleteFile);
                WriteHaulArrows(Data, IncompleteFile);

                string FileCopy = Path.Combine(FieldFolder, Path.GetFileName(FileName));
                if (!string.Equals(Path.GetFullPath(FileName), Path.GetFullPath(FileCopy), StringComparison.OrdinalIgnoreCase))
                    File.Copy(FileName, FileCopy, true);

                File.Move(IncompleteFile, DbFile);
            }
            catch
            {
                DeleteIncomplete(IncompleteFile);
                throw;
            }

            Progress?.Invoke(string.Format("{0:N0} bins, {1:N0} benchmarks, {2:N0} hauls, {3:N0} exclusions",
                Data.Bins.Count, Data.Benchmarks.Count, Data.Hauls.Count, Data.Exclusions.Count));
            Progress?.Invoke("Done.");
            return Data;
        }

        /// <summary>
        /// Creates the field database, without the haul arrows
        /// </summary>
        /// <param name="Data">Contents of the field</param>
        /// <param name="DbFile">Path and name of database to create</param>
        private static void WriteDatabase
            (
            AgFieldData Data,
            string DbFile
            )
        {
            // Field finds the grid from these corners. The extents in the file are the middles of the outermost bins
            // so they cannot be used
            UTM.ToLatLon(Data.UTMZone, Data.IsNorthernHemisphere, Data.MinX, Data.MinY, out double MinLat, out double MinLon);
            UTM.ToLatLon(Data.UTMZone, Data.IsNorthernHemisphere, Data.MaxX, Data.MaxY, out double MaxLat, out double MaxLon);

            Database Db = new Database();
            try
            {
                Db.CreateEmptyFieldDatabase(DbFile);
                Db.BulkInsertFieldStateRows(CreateFullGrid(Data));

                Db.SetData(Database.DataNames.GridWidth, Data.GridWidth);
                Db.SetData(Database.DataNames.GridHeight, Data.GridHeight);
                Db.SetData(Database.DataNames.MeanLat, Data.MeanLat);
                Db.SetData(Database.DataNames.MeanLon, Data.MeanLon);
                Db.SetData(Database.DataNames.MinX, Data.MinX);
                Db.SetData(Database.DataNames.MinY, Data.MinY);
                Db.SetData(Database.DataNames.MaxX, Data.MaxX);
                Db.SetData(Database.DataNames.MaxY, Data.MaxY);
                Db.SetData(Database.DataNames.MinLat, MinLat);
                Db.SetData(Database.DataNames.MinLon, MinLon);
                Db.SetData(Database.DataNames.MaxLat, MaxLat);
                Db.SetData(Database.DataNames.MaxLon, MaxLon);
                Db.SetData(Database.DataNames.CompletedCutCY, 0);
                Db.SetData(Database.DataNames.CompletedFillCY, 0);
                Db.SetData(Database.DataNames.TotalCutCY, Data.TotalCutCY);
                Db.SetData(Database.DataNames.TotalFillCY, Data.TotalFillCY);
                Db.SetData(Database.DataNames.CutFillRatio, Data.CutFillRatio);
                Db.SetBoolData(Database.DataNames.Calibrated, false);
                Db.SetBoolData(Database.DataNames.ProducerDesigner, true);
                Db.SetData(Database.DataNames.HeightOffsetM, 0);
                Db.SetData(Database.DataNames.EastingOffsetM, 0);
                Db.SetData(Database.DataNames.NorthingOffsetM, 0);

                for (int Index = 0; Index < Data.Benchmarks.Count; Index++)
                {
                    Benchmark Mark = Data.Benchmarks[Index];
                    string Name = string.IsNullOrWhiteSpace(Mark.Name) ? "BM" + (Index + 1) : Mark.Name;
                    Db.InsertBenchmarkRow(Mark.Location.Latitude, Mark.Location.Longitude, Name, Mark.Elevation);
                }
            }
            finally
            {
                Db.Close();
            }
        }

        /// <summary>
        /// Creates a row for every bin in the grid, because the rest of the application expects there to be no gaps.
        /// Bins that are not in the file are marked as outside of the field
        /// </summary>
        /// <param name="Data">Contents of the field</param>
        /// <returns>Rows for the database</returns>
        private static Database.BinState[] CreateFullGrid
            (
            AgFieldData Data
            )
        {
            Database.BinState[] Rows = new Database.BinState[Data.GridWidth * Data.GridHeight];

            foreach (AgFieldBin Bin in Data.Bins)
            {
                Rows[Bin.Y * Data.GridWidth + Bin.X] = new Database.BinState(
                    Bin.X, Bin.Y, Bin.InitialHeightM, Bin.CurrentHeightM, Bin.TargetHeightM, Bin.CentroidLat, Bin.CentroidLon);
            }

            for (int Index = 0; Index < Rows.Length; Index++)
            {
                Rows[Index] ??= new Database.BinState(
                    Index % Data.GridWidth, Index / Data.GridWidth,
                    Field.BIN_NO_DATA_SENTINEL, Field.BIN_NO_DATA_SENTINEL, Field.BIN_NO_DATA_SENTINEL, 0, 0);
            }

            return Rows;
        }

        /// <summary>
        /// Adds the haul arrows to the field database
        /// </summary>
        /// <param name="Data">Contents of the field</param>
        /// <param name="DbFile">Path and name of database</param>
        private static void WriteHaulArrows
            (
            AgFieldData Data,
            string DbFile
            )
        {
            SqliteConnectionStringBuilder Builder = new SqliteConnectionStringBuilder { DataSource = DbFile, Pooling = false };
            using SqliteConnection Connection = new SqliteConnection(Builder.ConnectionString);
            Connection.Open();
            using SqliteTransaction Transaction = Connection.BeginTransaction();
            using SqliteCommand Command = Connection.CreateCommand();
            Command.Transaction = Transaction;
            Command.CommandText = "INSERT INTO HaulArrows (Latitude, Longitude, Heading) VALUES (@Latitude, @Longitude, @Heading)";
            SqliteParameter Latitude = Command.Parameters.Add("@Latitude", SqliteType.Real);
            SqliteParameter Longitude = Command.Parameters.Add("@Longitude", SqliteType.Real);
            SqliteParameter Heading = Command.Parameters.Add("@Heading", SqliteType.Real);

            foreach (HaulDirection Arrow in Data.HaulArrows)
            {
                Latitude.Value = Arrow.Location.Latitude;
                Longitude.Value = Arrow.Location.Longitude;
                Heading.Value = Arrow.DirectionDeg;
                Command.ExecuteNonQuery();
            }

            Transaction.Commit();
        }

        /// <summary>
        /// Deletes what is left of an import that failed
        /// </summary>
        /// <param name="IncompleteFile">Path and name of incomplete database</param>
        private static void DeleteIncomplete
            (
            string IncompleteFile
            )
        {
            foreach (string Suffix in new string[] { "", "-wal", "-shm" })
            {
                try
                {
                    File.Delete(IncompleteFile + Suffix);
                }
                catch (IOException)
                {
                    // the reason that the import failed is more useful to the user than this one
                }
            }
        }
    }
}
