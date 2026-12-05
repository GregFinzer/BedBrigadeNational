using BedBrigade.Common.Enums;
using BedBrigade.Common.Logic;
using BedBrigade.Common.Models;
using BedBrigade.Data;
using Bogus.DataSets;
using KellermanSoftware.AddressParser;
using KellermanSoftware.NameParser;
using Microsoft.EntityFrameworkCore;
using Syncfusion.Licensing;
using Syncfusion.XlsIO;
using System;
using System.Collections.Generic;
using System.Text;
using BedBrigade.Common.Constants;
using KellermanSoftware.USPSStandardization;

namespace BedBrigade.Tests.Integration
{
    [TestFixture]
    public class ImportFromPolarisBedBrigadeOrg
    {
        private const string Reference = "Polaris Import 2026-12-05";
        private const string FilePath = @"C:\Users\gfinz\Documents\BedBrigade\_NationalWebsite\Imports\12_5_26 transfer to BB GC.xlsx";
        private const string ConnectionString =
            "server=localhost\\sqlexpress;database=bedbrigade;trusted_connection=SSPI;Encrypt=False";
        private NameParserLogic _nameParser = LibraryFactory.NameParser;
        private AddressParser _addressParser = LibraryFactory.AddressParser;
        private StandardizationLogic _standardizationLogic = LibraryFactory.StandardizationLogic;

        [Test, Ignore("Only run locally manually")]
        public async Task Import()
        {
            DataContext context = CreateDbContext(ConnectionString);
            SyncfusionLicenseProvider.RegisterLicense(LicenseLogic.SyncfusionLicenseKey);
            ExcelEngine excelEngine = new ExcelEngine();
            IApplication application = excelEngine.Excel;
            application.DefaultVersion = ExcelVersion.Xlsx;

            IWorkbook workbook = application.Workbooks.Open(FilePath);
            IWorksheet sheet = workbook.Worksheets.First();
            IRange usedRange = sheet.UsedRange;
            int lastRow = usedRange.LastRow;

            // Skip the first row since it is the header
            for (int i = 2; i <= lastRow; i++)
            {
                BedRequest request = new BedRequest();
                FillNames(request, usedRange, i);
                FillPhone(request, usedRange, i);

                request.Email = usedRange[i, 6].Value.ToString();
                FillAddress(request, usedRange, i);
                request.Status = BedRequestStatus.Waiting;
                request.CreateDate = DateTime.Parse(usedRange[i, 10].Value.ToString()); 
                request.CreateUser = "PolarisImport";
                request.UpdateUser = "PolarisImport";
                request.UpdateDate = DateTime.UtcNow;
                request.NumberOfBeds = int.Parse(usedRange[i, 12].Value.ToString());
                request.Notes = "No bed bugs.";
                request.LocationId = Defaults.GroveCityLocationId;
                request.Group = "GC";
                request.GenderAge = "Please ask";
                request.Reference = Reference;
                request.BedType = "Single Bed";
                request.PrimaryLanguage = "English"; 
                request.SpeakEnglish = "Yes";
                context.BedRequests.AddRange(request);
            }
            await context.SaveChangesAsync();
        }


        private void FillPhone(BedRequest request, IRange usedRange, int i)
        {
            request.Phone = StringUtil.ExtractDigits(usedRange[i, 5].Value.ToString());

            if (request.Phone.StartsWith("1"))
            {
                request.Phone = request.Phone.Substring(1);
            }
        }

        public DataContext CreateDbContext(string connectionString)
        {
            var optionsBuilder = new DbContextOptionsBuilder<DataContext>();
            optionsBuilder.UseSqlServer(connectionString);
            return new DataContext(optionsBuilder.Options);
        }

        private void FillAddress(BedRequest request, IRange usedRange, int i)
        {
            string combinedAddress = usedRange[i, 8].Value.ToString();
            string[] addressParts = combinedAddress.Split(',');
            request.PostalCode = addressParts[addressParts.Length - 1].Trim();
            request.State = addressParts[addressParts.Length - 2].Trim();
            request.City = addressParts[addressParts.Length - 3].Trim();

            if (addressParts.Length > 4)
            {
                request.Street = (String.Join(", ", addressParts, 0, 1)).Replace("  ", " ").Trim();
            }
            else
            {
                request.Street = addressParts[0].Trim();
            }

            request.Street = AddressHelper.FormatStreet(request.Street);
            
            var result = _addressParser.GetInfoForZipCode(request.PostalCode);
            request.Longitude = result.Longitude;
            request.Latitude = result.Latitude;
        }

        private void FillNames(BedRequest request, IRange usedRange, int i)
        {
            string name = usedRange[i, 4].Value.ToString();

            NameParts parsedName;
                
            if (name.Contains(","))
            {
                parsedName = _nameParser.ParseName(name, NameOrder.LastFirst);
            }
            else
            {
                parsedName = _nameParser.ParseName(name, NameOrder.FirstLast);
            }

            request.FirstName = parsedName.FirstName;
            request.LastName = parsedName.LastName;

            request.Names = usedRange[i, 3].Value.ToString();
        }
    }
}
