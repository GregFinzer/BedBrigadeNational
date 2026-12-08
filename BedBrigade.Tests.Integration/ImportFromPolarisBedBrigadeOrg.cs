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
        private const int RecipientName = 2;
        private const int ContactName = 3;
        private const int Phone = 4;
        private const int Email = 5;
        private const int Address = 6;
        private const int NumberOfBeds = 8;
        private const int Ages = 11;
        private const int Genders = 12;

        private const string Reference = "Polaris Import 2026-12-07";
        private const string FilePath = @"C:\Users\gfinz\Documents\BedBrigade\_NationalWebsite\Imports\Bed transfer 12_7_26 to GC.xlsx";
        private const string ConnectionString =
            "server=localhost\\sqlexpress;database=bedbrigade;trusted_connection=SSPI;Encrypt=False";
        private NameParserLogic _nameParser = LibraryFactory.NameParser;
        private AddressParser _addressParser = LibraryFactory.AddressParser;
        private StandardizationLogic _standardizationLogic = LibraryFactory.StandardizationLogic;

        [Test, Ignore("Run manually")]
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

                request.Email = usedRange[i, Email].Value.ToString();
                FillAddress(request, usedRange, i);
                request.Status = BedRequestStatus.Waiting;
                request.CreateDate = DateTime.UtcNow;
                request.CreateUser = "PolarisImport";
                request.UpdateUser = "PolarisImport";
                request.UpdateDate = DateTime.UtcNow;
                request.NumberOfBeds = int.Parse(usedRange[i, NumberOfBeds].Value.ToString());
                request.Notes = "No bed bugs.";
                request.LocationId = Defaults.GroveCityLocationId;
                request.Group = "GC";
                FillGenderAge(request, usedRange, i);
                request.Reference = Reference;
                request.BedType = "Single Bed";
                request.PrimaryLanguage = "English"; 
                request.SpeakEnglish = "Yes";
                context.BedRequests.AddRange(request);
            }
            await context.SaveChangesAsync();
        }

        private void FillGenderAge(BedRequest request, IRange usedRange, int i)
        {
            string ages = usedRange[i, Ages].Value.ToString();
            string genders = usedRange[i, Genders].Value.ToString();
            string allAges = StringUtil.ExtractDigits(ages);
            string defaultGenderAge = "Please ask";
            if (String.IsNullOrEmpty(allAges) || String.IsNullOrEmpty(genders))
            {
                request.GenderAge = defaultGenderAge;
            }
            else
            {
                string[] ageArray = ages.Split(';');
                string[] genderArray = genders.Split(';');

                StringBuilder genderAgeBuilder = new StringBuilder();

                if (ageArray.Length != genderArray.Length)
                {
                    request.GenderAge = defaultGenderAge;
                }
                else
                {
                    for (int j = 0; j < ageArray.Length; j++)
                    {
                        string age = ageArray[j].Trim();
                        string gender = genderArray[j].Trim();
                        if (!string.IsNullOrEmpty(age) && !string.IsNullOrEmpty(gender))
                        {
                            switch (gender)
                            {
                                case "Male":
                                    gender = "B";
                                    break;
                                case "Female":
                                    gender = "G";
                                    break;
                                default:
                                    gender = "U";
                                    break;
                            }
                            if (genderAgeBuilder.Length > 0)
                            {
                                genderAgeBuilder.Append(" ");
                            }
                            genderAgeBuilder.Append($"{gender}/{age}");
                        }
                    }
                    request.GenderAge = genderAgeBuilder.Length > 0 ? genderAgeBuilder.ToString() : defaultGenderAge;
                }
            }
        }


        private void FillPhone(BedRequest request, IRange usedRange, int i)
        {
            request.Phone = StringUtil.ExtractDigits(usedRange[i, Phone].Value.ToString());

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
            string combinedAddress = usedRange[i, Address].Value.ToString();
            string[] addressParts = combinedAddress.Split(',');
            request.PostalCode = addressParts[addressParts.Length - 1].Trim();
            request.State = addressParts[addressParts.Length - 2].Trim();
            request.City = addressParts[addressParts.Length - 3].Trim();

            request.Street = addressParts[0].Trim();
            request.Street = AddressHelper.FormatStreet(request.Street);

            if (addressParts.Length > 4)
            {
                request.Street = request.Street + " " + addressParts[1].Trim();
            }

            var result = _addressParser.GetInfoForZipCode(request.PostalCode);
            request.Longitude = result.Longitude;
            request.Latitude = result.Latitude;
        }

        private void FillNames(BedRequest request, IRange usedRange, int i)
        {
            string name = usedRange[i, ContactName].Value.ToString();

            NameParts parsedName;
                
            if (name.Contains(","))
            {
                parsedName = _nameParser.ParseName(name, NameOrder.LastFirst);
            }
            else
            {
                parsedName = _nameParser.ParseName(name, NameOrder.FirstLast);
            }

            request.FirstName = parsedName.FirstName ?? "Unknown";
            request.LastName = parsedName.LastName ?? "Unknown";

            request.Names = usedRange[i, RecipientName].Value.ToString();
        }
    }
}
