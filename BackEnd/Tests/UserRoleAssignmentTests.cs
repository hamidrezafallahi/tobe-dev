using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>User directory role permissions and workbook transfers.</summary>
public class UserRoleAssignmentTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public UserRoleAssignmentTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Theory]
    [InlineData("staff@institute.local", "Director", HttpStatusCode.Forbidden)]
    [InlineData("staff@institute.local", "Developer", HttpStatusCode.Forbidden)]
    [InlineData("staff@institute.local", "Staff", HttpStatusCode.Forbidden)]
    [InlineData("staff@institute.local", "Teacher", HttpStatusCode.OK)]
    [InlineData("director@institute.local", "Developer", HttpStatusCode.Forbidden)]
    [InlineData("director@institute.local", "Director", HttpStatusCode.OK)]
    [InlineData("director@institute.local", "Staff", HttpStatusCode.OK)]
    [InlineData("developer@institute.local", "Developer", HttpStatusCode.Forbidden)]
    [InlineData("developer@institute.local", "Director", HttpStatusCode.OK)]
    [InlineData("developer@institute.local", "Staff", HttpStatusCode.OK)]
    public async Task Create_user_respects_caller_role(string callerEmail, string role, HttpStatusCode expected)
    {
        var caller = await LoginAsync(callerEmail, "ChangeMe!123");
        using var req = AuthedJson(caller, HttpMethod.Post, "/api/Users", new
{
    email = $"ra{Guid.NewGuid():N}"[..12] + "@institute.local",
    firstName = "Role",
    lastName = "Assignment",
    password = "Account#12345",
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    role,
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        Assert.Equal(expected, (await _client.SendAsync(req)).StatusCode);
    }

    [Theory]
    [InlineData("staff@institute.local", "Director", HttpStatusCode.Forbidden)]
    [InlineData("staff@institute.local", "Staff", HttpStatusCode.Forbidden)]
    [InlineData("director@institute.local", "Director", HttpStatusCode.OK)]
    [InlineData("developer@institute.local", "Staff", HttpStatusCode.OK)]
    [InlineData("developer@institute.local", "Developer", HttpStatusCode.Forbidden)]
    public async Task Promotion_respects_caller_role(string callerEmail, string role, HttpStatusCode expected)
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var caller = await LoginAsync(callerEmail, "ChangeMe!123");
        var studentId = await CreateUserAsync(director, "Student");

        using var req = AuthedJson(caller, HttpMethod.Put, $"/api/Users/{studentId}", new
{
    firstName = "Promoted",
    lastName = "Fixture",
    phone = (string? )null,
    role,
    isActive = true,
    newPassword = (string? )null,
    phoneCountryCode = "IR"
});
        Assert.Equal(expected, (await _client.SendAsync(req)).StatusCode);

        var user = await GetJsonAsync(director, $"/api/Users/{studentId}");
        Assert.Equal(expected == HttpStatusCode.OK ? role : "Student", user.GetProperty("data").GetProperty("role").GetString());
    }

    [Fact]
    public async Task Staff_cannot_reset_password_or_delete_a_director()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var staff = await LoginAsync("staff@institute.local", "ChangeMe!123");
        var targetId = await CreateUserAsync(director, "Director");

        using var reset = AuthedJson(staff, HttpMethod.Put, $"/api/Users/{targetId}", new
{
    firstName = "Target",
    lastName = "Director",
    phone = (string? )null,
    role = "Director",
    isActive = true,
    newPassword = "Takeover#12345",
    phoneCountryCode = "IR"
});
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(reset)).StatusCode);

        using var delete = new HttpRequestMessage(HttpMethod.Delete, $"/api/Users/{targetId}");
        delete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", staff);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(delete)).StatusCode);

        var user = await GetJsonAsync(director, $"/api/Users/{targetId}");
        Assert.True(user.GetProperty("data").GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task Staff_can_still_edit_a_student()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var staff = await LoginAsync("staff@institute.local", "ChangeMe!123");
        var studentId = await CreateUserAsync(director, "Student");

        using var req = AuthedJson(staff, HttpMethod.Put, $"/api/Users/{studentId}", new
{
    firstName = "Renamed",
    lastName = "Student",
    phone = (string? )null,
    role = "Student",
    isActive = true,
    newPassword = "Student#54321",
    phoneCountryCode = "IR"
});
        (await _client.SendAsync(req)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Staff_import_creates_and_updates_valid_rows_and_reports_failed_rows()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var staff = await LoginAsync("staff@institute.local", "ChangeMe!123");
        var studentId = await CreateUserAsync(director, "Student");
        var directorId = await CreateUserAsync(director, "Director");
        var identityTargetId = await CreateUserAsync(director, "Student");
        var email = $"import-{Guid.NewGuid():N}@institute.local";
        var bytes = Workbook(
            ["ID", "FullName", "Email", "Phone", "Role", "Password", "IsActive", "IsForeignNational", "Username"],
            [null, "Imported Student", email, "۰۹۱۲۳۴۵۶۷۸۹", "Student", "Account#12345", null, "FALSE", "0123456789"],
            [$"{studentId}", "Renamed Student", null, null, null, null, "FALSE"],
            [$"{directorId}", "Unauthorized name"],
            ["2147483647", "Unknown target"],
            ["invalid", "Invalid target"],
            [null, "Duplicate email", email, null, "Student", "Account#12345", null, "TRUE", $"fixture.{Guid.NewGuid():N}"],
            [null, "New Staff", $"import-{Guid.NewGuid():N}@institute.local", null, "Staff", "Account#12345", null, "TRUE", $"fixture.{Guid.NewGuid():N}"],
            [$"{identityTargetId}", "Updated Contact", "updated-import@institute.local", "09121234567"]);

        using var request = ImportRequest(staff, bytes);
        using var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var result = body.RootElement.GetProperty("data");
        Assert.Equal(1, result.GetProperty("created").GetInt32());
        Assert.Equal(2, result.GetProperty("updated").GetInt32());
        Assert.Equal(new uint[] { 4, 5, 6, 7, 8 }, result.GetProperty("errors").EnumerateArray()
            .Select(error => error.GetProperty("row").GetUInt32()));
        Assert.Equal("you_cannot_change_an_account_with_this_role",
            result.GetProperty("errors")[0].GetProperty("code").GetString());
        Assert.Equal("you_cannot_create_an_account_with_this_role",
            result.GetProperty("errors")[4].GetProperty("code").GetString());

        var changed = (await GetJsonAsync(staff, $"/api/Users/{identityTargetId}")).GetProperty("data");
        Assert.Equal("Updated Contact", changed.GetProperty("fullName").GetString());
        Assert.Equal("updated-import@institute.local", changed.GetProperty("email").GetString());
        Assert.Equal("+989121234567", changed.GetProperty("phone").GetString());
        var student = (await GetJsonAsync(staff, $"/api/Users/{studentId}")).GetProperty("data");
        Assert.Equal("Renamed Student", student.GetProperty("fullName").GetString());
        Assert.NotNull(student.GetProperty("email").GetString());
        Assert.Equal("Student", student.GetProperty("role").GetString());
        Assert.False(student.GetProperty("isActive").GetBoolean());
        var users = (await GetJsonAsync(staff, "/api/Users?role=Student")).GetProperty("data");
        var imported = Assert.Single(users.EnumerateArray(), user => user.GetProperty("email").GetString() == email);
        Assert.Equal("+989123456789", imported.GetProperty("phone").GetString());
    }

    [Theory]
    [InlineData("staff@institute.local", HttpStatusCode.OK)]
    [InlineData("director@institute.local", HttpStatusCode.OK)]
    [InlineData("developer@institute.local", HttpStatusCode.OK)]
    [InlineData("student@institute.local", HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Excel_export_downloads_the_full_directory_for_admin_roles(string? email, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/Users/export.xlsx?role=Student");
        if (email is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await LoginAsync(email, "ChangeMe!123"));

        using var response = await _client.SendAsync(request);
        Assert.Equal(expected, response.StatusCode);
        if (expected != HttpStatusCode.OK)
            return;

        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("users.xlsx", response.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var stream = await response.Content.ReadAsStreamAsync();
        using var workbook = SpreadsheetDocument.Open(stream, false);
        var rows = workbook.WorkbookPart!.WorksheetParts.Single().Worksheet.GetFirstChild<SheetData>()!
            .Elements<Row>().ToList();
        Assert.Equal(new[] { "ID", "FullName", "Email", "Phone", "Role", "Password", "IsActive", "IsForeignNational", "Username", "MustChangePassword" },
            rows[0].Elements<Cell>().Select(cell => cell.InnerText));
        var roles = rows.Skip(1).Select(row => row.Elements<Cell>().ElementAt(4).InnerText).ToArray();
        Assert.Contains("Student", roles);
        Assert.Contains("Teacher", roles);
        Assert.Contains("Staff", roles);
        Assert.Contains("Director", roles);
        Assert.Contains("Developer", roles);
        Assert.All(rows.Skip(1), row => {
            var cells=row.Elements<Cell>().ToArray();
            Assert.Equal("",cells[5].InnerText);
            Assert.Equal("",cells[7].InnerText);
            Assert.Equal("",cells[8].InnerText);
        });
    }

    [Fact]
    public async Task New_template_supports_shared_phones_and_optional_email_and_legacy_updates_only()
    {
        var director=await LoginAsync("director@institute.local","ChangeMe!123");
        var first=$"fixture.{Guid.NewGuid():N}";
        var second=$"fixture.{Guid.NewGuid():N}";
        using var anonymousTemplate=await _client.GetAsync("/api/Users/template.xlsx");
        Assert.Equal(HttpStatusCode.Unauthorized,anonymousTemplate.StatusCode);
        using var templateReq=new HttpRequestMessage(HttpMethod.Get,"/api/Users/template.xlsx");
        templateReq.Headers.Authorization=new AuthenticationHeaderValue("Bearer",director);
        using var templateRes=await _client.SendAsync(templateReq);
        templateRes.EnsureSuccessStatusCode();
        using var templateStream=await templateRes.Content.ReadAsStreamAsync();
        using var template=SpreadsheetDocument.Open(templateStream,false);
        Assert.Equal(2,template.WorkbookPart!.Workbook.Sheets!.Elements<Sheet>().Count());
        var usersSheet=(WorksheetPart)template.WorkbookPart.GetPartById(template.WorkbookPart.Workbook.Sheets.Elements<Sheet>().First().Id!.Value!);
        Assert.Equal("Username",usersSheet.Worksheet.GetFirstChild<SheetData>()!.Elements<Row>().First().Elements<Cell>().Last().InnerText);
        Assert.Equal(1u,usersSheet.Worksheet.GetFirstChild<Columns>()!.Elements<Column>().Single(c=>c.Min!.Value==9).Style!.Value);

        var bytes=Workbook(
            ["ID","FullName","Email","Phone","Role","Password","IsActive","IsForeignNational","Username"],
            [null,"First",null,"+12025550123","Student","Account#12345",null,"TRUE",first],
            [null,"Second",null,"+12025550123","Student","Account#12345",null,"TRUE",second],
            [null,"Invalid ID",null,null,"Student","Account#12345",null,"FALSE","0123456780"],
            [null,"Duplicate",null,null,"Student","Account#12345",null,"TRUE",first]);
        using var req=ImportRequest(director,bytes);
        using var response=await _client.SendAsync(req);
        response.EnsureSuccessStatusCode();
        var result=JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal(2,result.GetProperty("created").GetInt32());
        Assert.Equal(2,result.GetProperty("errors").GetArrayLength());
        Assert.NotEmpty(await LoginAsync(first,"Account#12345"));
        Assert.NotEmpty(await LoginAsync(second,"Account#12345"));

        var id=await CreateUserAsync(director,"Student");
        var legacy=Workbook(["ID","FullName","Email","Phone","Role","Password","IsActive"],
            [$"{id}","Legacy update"],[null,"Legacy creation","new@example.invalid",null,"Student","Account#12345"]);
        using var legacyReq=ImportRequest(director,legacy);
        using var legacyRes=await _client.SendAsync(legacyReq);
        legacyRes.EnsureSuccessStatusCode();
        var legacyResult=JsonDocument.Parse(await legacyRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal(1,legacyResult.GetProperty("updated").GetInt32());
        Assert.Equal(0,legacyResult.GetProperty("created").GetInt32());
        Assert.Single(legacyResult.GetProperty("errors").EnumerateArray());

        // A safe directory-export row can be imported without clearing private identity fields.
        var exportRow=Workbook(
            ["ID","FullName","Email","Phone","Role","Password","IsActive","IsForeignNational","Username","MustChangePassword"],
            [$"{id}","Safe roundtrip",null,null,"Student",null,"TRUE",null,null,"TRUE"]);
        using var roundtripReq=ImportRequest(director,exportRow);
        using var roundtripRes=await _client.SendAsync(roundtripReq);
        roundtripRes.EnsureSuccessStatusCode();
        var roundtrip=JsonDocument.Parse(await roundtripRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal(1,roundtrip.GetProperty("updated").GetInt32());
        Assert.Empty(roundtrip.GetProperty("errors").EnumerateArray());
    }

    [Fact]
    public async Task Excel_import_requires_staff_access_and_rejects_bad_headers()
    {
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var bytes = Workbook(["Wrong", "FullName"], [null, "No user"]);
        using var forbidden = ImportRequest(student, bytes);
        using var invalid = ImportRequest(director, bytes);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(forbidden)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(invalid)).StatusCode);
    }

    private static HttpRequestMessage ImportRequest(string token, byte[] bytes)
    {
        var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(bytes), "file", "users.xlsx");
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/Users/import") { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    private static byte[] Workbook(params string?[][] values)
    {
        using var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, DocumentFormat.OpenXml.SpreadsheetDocumentType.Workbook))
        {
            var book = document.AddWorkbookPart();
            book.Workbook = new Workbook();
            var sheet = book.AddNewPart<WorksheetPart>();
            var rows = new SheetData();
            sheet.Worksheet = new Worksheet(rows);
            book.Workbook.AppendChild(new Sheets()).Append(new Sheet
            {
                Id = book.GetIdOfPart(sheet),
                SheetId = 1,
                Name = "Users"
            });
            for (var index = 0; index < values.Length; index++)
            {
                var row = rows.AppendChild(new Row { RowIndex = (uint)(index + 1) });
                for (var column = 0; column < values[index].Length; column++)
                {
                    if (values[index][column] is not { } value)
                        continue;
                    row.Append(new Cell
                    {
                        CellReference = $"{(char)('A' + column)}{index + 1}",
                        DataType = CellValues.InlineString,
                        InlineString = new InlineString(new Text(value))
                    });
                }
            }
        }
        return stream.ToArray();
    }

    private async Task<int> CreateUserAsync(string token, string role)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    email = $"ra{Guid.NewGuid():N}"[..12] + "@institute.local",
    firstName = ($"Target {role}").Split(' ', 2)[0],
    lastName = ($"Target {role}").Contains(' ') ? ($"Target {role}")[(($"Target {role}").IndexOf(' ') + 1)..] : "Fixture",
    password = "Account#12345",
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    role,
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var res = await _client.PostAsJsonAsync("/api/Identity/login", new { email, password });
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean(), json.ToString());
        return json.GetProperty("data").GetProperty("accessToken").GetString()!;
    }

    private async Task<JsonElement> GetJsonAsync(string token, string url)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
    }

    private static HttpRequestMessage AuthedJson(string token, HttpMethod method, string url, object body)
    {
        var req = new HttpRequestMessage(method, url) { Content = JsonContent.Create(body) };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return req;
    }
}
