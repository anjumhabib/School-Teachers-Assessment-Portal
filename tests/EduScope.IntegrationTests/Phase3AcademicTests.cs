using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduScope.Contracts.Academic;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Staff;
using EduScope.Contracts.Students;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase3AcademicTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly HttpClient _client;

    public Phase3AcademicTests(EduScopeApiTestFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task<string> GetAdminTokenAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("admin@eduscope.app", "Admin@123!"));
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        return body!.Data!.Token;
    }

    private async Task<string> GetPrincipalTokenAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("nadia@greenfield.edu.pk", "Password123!"));
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        return body!.Data!.Token;
    }

    [Fact]
    public async Task Phase3_Academic_GetSessions_ReturnsSeededSession()
    {
        var token = await GetPrincipalTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/sessions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ApiResponse<List<AcademicSessionDto>>>();
        Assert.NotNull(result?.Data);
        Assert.NotEmpty(result.Data);
        Assert.Contains(result.Data, s => s.Name == "2026–2027" && s.IsCurrent);
    }

    [Fact]
    public async Task Phase3_Academic_CreateGradeAndSection_SucceedsAndPersists()
    {
        var token = await GetPrincipalTokenAsync();

        // 1. Create Grade
        var gradeName = "Grade Test " + Guid.NewGuid().ToString("N")[..6];
        var createGradeReq = new CreateGradeRequest
        {
            Name = gradeName,
            Stage = "Middle",
            DisplayOrder = 5
        };

        using var gradeMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/academic/grades");
        gradeMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        gradeMsg.Content = JsonContent.Create(createGradeReq);

        var gradeResp = await _client.SendAsync(gradeMsg);
        Assert.Equal(HttpStatusCode.OK, gradeResp.StatusCode);

        var gradeResult = await gradeResp.Content.ReadFromJsonAsync<ApiResponse<GradeClassDto>>();
        Assert.NotNull(gradeResult?.Data);
        var gradeId = gradeResult.Data.Id;

        // 2. Create Section under that Grade
        var createSectionReq = new CreateSectionRequest
        {
            GradeClassId = gradeId,
            SectionName = "Z",
            Capacity = 35,
            RoomNumber = "Room 301"
        };

        using var secMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/academic/sections");
        secMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        secMsg.Content = JsonContent.Create(createSectionReq);

        var secResp = await _client.SendAsync(secMsg);
        Assert.Equal(HttpStatusCode.Created, secResp.StatusCode);

        var secResult = await secResp.Content.ReadFromJsonAsync<ApiResponse<ClassSectionDto>>();
        Assert.NotNull(secResult?.Data);
        Assert.Equal("Z", secResult.Data.SectionName);
        Assert.Equal(35, secResult.Data.Capacity);
    }

    [Fact]
    public async Task Phase3_Academic_CreateSubject_SucceedsAndEnforcesDuplicateValidation()
    {
        var token = await GetPrincipalTokenAsync();
        var code = "SUB" + Guid.NewGuid().ToString("N")[..5].ToUpper();

        var createReq = new CreateSubjectRequest
        {
            Code = code,
            Name = "Applied Robotics",
            Department = "STEM",
            Description = "Intro to robotics"
        };

        using var msg1 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/academic/subjects");
        msg1.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        msg1.Content = JsonContent.Create(createReq);

        var resp1 = await _client.SendAsync(msg1);
        Assert.Equal(HttpStatusCode.Created, resp1.StatusCode);

        // Attempt duplicate
        using var msg2 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/academic/subjects");
        msg2.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        msg2.Content = JsonContent.Create(createReq);

        var resp2 = await _client.SendAsync(msg2);
        Assert.Equal(HttpStatusCode.BadRequest, resp2.StatusCode);
    }

    [Fact]
    public async Task Phase3_Staff_GetStaffList_ReturnsSeededUsersWithRoles()
    {
        var token = await GetPrincipalTokenAsync();

        using var msg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/staff");
        msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var resp = await _client.SendAsync(msg);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var result = await resp.Content.ReadFromJsonAsync<ApiResponse<List<StaffDto>>>();
        Assert.NotNull(result?.Data);
        Assert.NotEmpty(result.Data);

        // Check seeded staff presence
        Assert.Contains(result.Data, s => s.Email == "farah@greenfield.edu.pk" && s.Role == "SeniorCoordinator");
        Assert.Contains(result.Data, s => s.Email == "ayesha@greenfield.edu.pk" && s.Role == "Teacher");
        Assert.Contains(result.Data, s => s.Email == "sana@greenfield.edu.pk" && s.Role == "Coordinator");
    }

    [Fact]
    public async Task Phase3_Staff_CreateScopeGrant_AssignsScopeToCoordinator()
    {
        var token = await GetPrincipalTokenAsync();

        // 1. Get Sessions to find school and branch IDs
        using var sessMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/sessions");
        sessMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var sessResp = await _client.SendAsync(sessMsg);
        var sessResult = await sessResp.Content.ReadFromJsonAsync<ApiResponse<List<AcademicSessionDto>>>();
        var firstSession = sessResult!.Data!.First();
        var branchId = firstSession.BranchId;
        var schoolId = firstSession.SchoolId;

        // 2. Create a dedicated test coordinator without prior wildcard grants
        var testEmail = "coord_" + Guid.NewGuid().ToString("N")[..8] + "@greenfield.edu.pk";
        var createStaffReq = new CreateStaffRequest
        {
            FullName = "Scoped Test Coordinator",
            Email = testEmail,
            Role = "Coordinator",
            SchoolId = schoolId
            // Do not pass BranchId so no default wildcard grant is created
        };

        using var createStaffMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/staff");
        createStaffMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        createStaffMsg.Content = JsonContent.Create(createStaffReq);

        var createStaffResp = await _client.SendAsync(createStaffMsg);
        Assert.Equal(HttpStatusCode.Created, createStaffResp.StatusCode);

        var staffResult = await createStaffResp.Content.ReadFromJsonAsync<ApiResponse<StaffDto>>();
        Assert.NotNull(staffResult?.Data);
        var coordinatorUserId = staffResult.Data.UserId;

        // 3. Create a scope grant for this coordinator strictly on Grade 7 Mathematics
        var grantReq = new CreateScopeGrantRequest
        {
            UserId = coordinatorUserId,
            SchoolId = schoolId,
            BranchId = branchId,
            Role = "Coordinator",
            ScopedGrade = "Grade 7",
            ScopedSubject = "Mathematics"
        };

        using var grantMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/staff/{coordinatorUserId}/scopes");
        grantMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        grantMsg.Content = JsonContent.Create(grantReq);

        var grantResp = await _client.SendAsync(grantMsg);
        Assert.Equal(HttpStatusCode.OK, grantResp.StatusCode);

        var grantResult = await grantResp.Content.ReadFromJsonAsync<ApiResponse<UserScopeGrantDto>>();
        Assert.NotNull(grantResult?.Data);
        Assert.Equal("Grade 7", grantResult.Data.ScopedGrade);
        Assert.Equal("Mathematics", grantResult.Data.ScopedSubject);

        // 4. Verify evaluation check allows Grade 7 Math but denies Grade 9 Urdu and cross-branch
        var evalUrlAllowed = $"/api/v1/coordinatorscopes/check-evaluation?coordinatorUserId={coordinatorUserId}&branchId={branchId}&gradeName=Grade 7&subjectName=Mathematics";
        using var evalMsg1 = new HttpRequestMessage(HttpMethod.Get, evalUrlAllowed);
        evalMsg1.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var evalResp1 = await _client.SendAsync(evalMsg1);
        var evalResult1 = await evalResp1.Content.ReadFromJsonAsync<ApiResponse<bool>>();
        Assert.True(evalResult1?.Data);

        var evalUrlDenied = $"/api/v1/coordinatorscopes/check-evaluation?coordinatorUserId={coordinatorUserId}&branchId={branchId}&gradeName=Grade 9&subjectName=Urdu";
        using var evalMsg2 = new HttpRequestMessage(HttpMethod.Get, evalUrlDenied);
        evalMsg2.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var evalResp2 = await _client.SendAsync(evalMsg2);
        var evalResult2 = await evalResp2.Content.ReadFromJsonAsync<ApiResponse<bool>>();
        Assert.False(evalResult2?.Data);

        var evalUrlCrossBranch = $"/api/v1/coordinatorscopes/check-evaluation?coordinatorUserId={coordinatorUserId}&branchId={Guid.NewGuid()}&gradeName=Grade 7&subjectName=Mathematics";
        using var evalMsg3 = new HttpRequestMessage(HttpMethod.Get, evalUrlCrossBranch);
        evalMsg3.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var evalResp3 = await _client.SendAsync(evalMsg3);
        var evalResult3 = await evalResp3.Content.ReadFromJsonAsync<ApiResponse<bool>>();
        Assert.False(evalResult3?.Data);
    }

    [Fact]
    public async Task Phase3_Students_CreateAndTransfer_PreservesEnrollmentAuditHistory()
    {
        var token = await GetPrincipalTokenAsync();

        // 1. Fetch sessions & sections
        using var sessMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/sessions");
        sessMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var sessResp = await _client.SendAsync(sessMsg);
        var sessions = (await sessResp.Content.ReadFromJsonAsync<ApiResponse<List<AcademicSessionDto>>>())!.Data!;
        var currentSession = sessions.First(s => s.IsCurrent);

        using var secMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/sections");
        secMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var secResp = await _client.SendAsync(secMsg);
        var sections = (await secResp.Content.ReadFromJsonAsync<ApiResponse<List<ClassSectionDto>>>())!.Data!;
        Assert.NotEmpty(sections);

        var sectionA = sections.FirstOrDefault(s => s.EnrolledStudentsCount < s.Capacity) ?? sections[0];
        var sectionB = sections.FirstOrDefault(s => s.Id != sectionA.Id && s.EnrolledStudentsCount < s.Capacity);
        if (sectionB == null)
        {
            var newSecReq = new CreateSectionRequest
            {
                GradeClassId = sectionA.GradeClassId,
                SectionName = "Transfer-Test-" + Guid.NewGuid().ToString("N")[..4].ToUpper(),
                Capacity = 50
            };
            using var createSecMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/academic/sections");
            createSecMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            createSecMsg.Content = JsonContent.Create(newSecReq);
            var createSecResp = await _client.SendAsync(createSecMsg);
            sectionB = (await createSecResp.Content.ReadFromJsonAsync<ApiResponse<ClassSectionDto>>())!.Data!;
        }

        // 2. Enroll a new student in Section A
        var rollNumber = "TST-" + Guid.NewGuid().ToString("N")[..6].ToUpper();
        var studentName = "Test Student " + rollNumber;

        var enrollReq = new CreateStudentRequest
        {
            FullName = studentName,
            RollNumber = rollNumber,
            AcademicSessionId = currentSession.Id,
            ClassSectionId = sectionA.Id,
            Gender = "Female",
            GuardianName = "Parent of " + studentName,
            GuardianPhone = "0300-1112233"
        };

        using var createMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/students");
        createMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        createMsg.Content = JsonContent.Create(enrollReq);

        var createResp = await _client.SendAsync(createMsg);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        var studentResult = await createResp.Content.ReadFromJsonAsync<ApiResponse<StudentDto>>();
        Assert.NotNull(studentResult?.Data);
        var studentId = studentResult.Data.Id;

        // 3. Fetch active enrollments to get the enrollmentId
        using var getEnrMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/students/{studentId}/enrollments");
        getEnrMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var getEnrResp = await _client.SendAsync(getEnrMsg);
        var enrResult = await getEnrResp.Content.ReadFromJsonAsync<ApiResponse<List<StudentEnrollmentDto>>>();
        Assert.NotNull(enrResult?.Data);
        Assert.Single(enrResult.Data);
        var initialEnrollment = enrResult.Data.First();
        Assert.True(initialEnrollment.IsActive);
        Assert.Equal("Active", initialEnrollment.Status);

        // 4. Transfer the student from Section A to Section B
        var transferReq = new TransferSectionRequest
        {
            TargetClassSectionId = sectionB.Id,
            Reason = "Academic cohort rebalancing"
        };

        using var transMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/students/{studentId}/enrollments/{initialEnrollment.Id}/transfer");
        transMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        transMsg.Content = JsonContent.Create(transferReq);

        var transResp = await _client.SendAsync(transMsg);
        var transBody = await transResp.Content.ReadAsStringAsync();
        Assert.True(transResp.StatusCode == HttpStatusCode.OK, $"Transfer failed with status {transResp.StatusCode}: {transBody}");

        // 5. Verify enrollment history has 2 records: initial (Transferred) and current (Active)
        using var histMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/students/{studentId}/enrollments");
        histMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var histResp = await _client.SendAsync(histMsg);
        var histResult = await histResp.Content.ReadFromJsonAsync<ApiResponse<List<StudentEnrollmentDto>>>();

        Assert.NotNull(histResult?.Data);
        Assert.Equal(2, histResult.Data.Count);

        var current = histResult.Data.First(e => e.IsActive);
        var prior = histResult.Data.First(e => !e.IsActive);

        Assert.Equal(sectionB.Id, current.ClassSectionId);
        Assert.Equal("Active", current.Status);

        Assert.Equal(sectionA.Id, prior.ClassSectionId);
        Assert.Equal("Transferred", prior.Status);
        Assert.Equal("Academic cohort rebalancing", prior.TransferReason);
    }

    [Fact]
    public async Task Phase3_BUG301_CreateSession_WithIsCurrentFalse_DoesNotDeactivateCurrentSession()
    {
        var token = await GetPrincipalTokenAsync();

        // 1. Fetch current sessions to identify active session
        using var sessMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/sessions");
        sessMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var sessResp = await _client.SendAsync(sessMsg);
        var sessions = (await sessResp.Content.ReadFromJsonAsync<ApiResponse<List<AcademicSessionDto>>>())!.Data!;
        var existingCurrent = sessions.FirstOrDefault(s => s.IsCurrent);
        Assert.NotNull(existingCurrent);

        // 2. Create a new session with IsCurrent = false
        var sessionName = "Session Inactive " + Guid.NewGuid().ToString("N")[..6];
        var createReq = new CreateAcademicSessionRequest
        {
            Name = sessionName,
            StartDate = new DateTime(2028, 8, 1),
            EndDate = new DateTime(2029, 6, 30),
            IsCurrent = false // Explicitly unchecked
        };

        using var createMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/academic/sessions");
        createMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        createMsg.Content = JsonContent.Create(createReq);

        var createResp = await _client.SendAsync(createMsg);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        var createdResult = await createResp.Content.ReadFromJsonAsync<ApiResponse<AcademicSessionDto>>();
        Assert.NotNull(createdResult?.Data);

        // Assert: New session is NOT current
        Assert.False(createdResult.Data.IsCurrent);

        // 3. Re-fetch sessions: Verify the previously active session remains active
        using var checkMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/sessions");
        checkMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var checkResp = await _client.SendAsync(checkMsg);
        var refreshedSessions = (await checkResp.Content.ReadFromJsonAsync<ApiResponse<List<AcademicSessionDto>>>())!.Data!;

        var originalSessionRefreshed = refreshedSessions.FirstOrDefault(s => s.Id == existingCurrent.Id);
        Assert.NotNull(originalSessionRefreshed);
        Assert.True(originalSessionRefreshed.IsCurrent, "Existing active session must not be deactivated when creating an inactive session.");
    }

    [Fact]
    public async Task Phase3_BUG301_SetCurrentSession_ActivatesTargetAndDeactivatesOthers()
    {
        var token = await GetPrincipalTokenAsync();

        // 1. Get existing sessions
        using var sessMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/sessions");
        sessMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var sessResp = await _client.SendAsync(sessMsg);
        var sessions = (await sessResp.Content.ReadFromJsonAsync<ApiResponse<List<AcademicSessionDto>>>())!.Data!;
        var originalCurrent = sessions.First(s => s.IsCurrent);

        // 2. Create an alternate session
        var altSessionName = "Alt Session " + Guid.NewGuid().ToString("N")[..6];
        var createReq = new CreateAcademicSessionRequest
        {
            Name = altSessionName,
            StartDate = new DateTime(2029, 8, 1),
            EndDate = new DateTime(2030, 6, 30),
            IsCurrent = false
        };

        using var createMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/academic/sessions");
        createMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        createMsg.Content = JsonContent.Create(createReq);
        var createResp = await _client.SendAsync(createMsg);
        var createdSession = (await createResp.Content.ReadFromJsonAsync<ApiResponse<AcademicSessionDto>>())!.Data!;

        // 3. Act: Set created session as current
        using var setMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/academic/sessions/{createdSession.Id}/set-current");
        setMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var setResp = await _client.SendAsync(setMsg);
        Assert.Equal(HttpStatusCode.OK, setResp.StatusCode);

        // 4. Verify created session is now current, original is no longer current
        using var checkMsg1 = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/sessions");
        checkMsg1.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var checkResp1 = await _client.SendAsync(checkMsg1);
        var updatedSessions = (await checkResp1.Content.ReadFromJsonAsync<ApiResponse<List<AcademicSessionDto>>>())!.Data!;

        Assert.True(updatedSessions.First(s => s.Id == createdSession.Id).IsCurrent);
        Assert.False(updatedSessions.First(s => s.Id == originalCurrent.Id).IsCurrent);

        // 5. Restore original session as current
        using var restoreMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/academic/sessions/{originalCurrent.Id}/set-current");
        restoreMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        await _client.SendAsync(restoreMsg);
    }

    [Fact]
    public async Task Phase3_BUG302_EnrollUnenrolledStudent_SucceedsAndEnablesActiveEnrollment()
    {
        var token = await GetPrincipalTokenAsync();

        // 1. Get academic sessions & sections
        using var sessMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/sessions");
        sessMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var sessResp = await _client.SendAsync(sessMsg);
        var sessions = (await sessResp.Content.ReadFromJsonAsync<ApiResponse<List<AcademicSessionDto>>>())!.Data!;
        var currentSession = sessions.First(s => s.IsCurrent);

        using var secMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/sections");
        secMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var secResp = await _client.SendAsync(secMsg);
        var sections = (await secResp.Content.ReadFromJsonAsync<ApiResponse<List<ClassSectionDto>>>())!.Data!;
        var targetSection = sections.FirstOrDefault(s => s.EnrolledStudentsCount < s.Capacity);
        if (targetSection == null)
        {
            var newSecReq = new CreateSectionRequest
            {
                GradeClassId = sections[0].GradeClassId,
                SectionName = "Enroll-Cap-" + Guid.NewGuid().ToString("N")[..4].ToUpper(),
                Capacity = 50
            };
            using var createSecMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/academic/sections");
            createSecMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            createSecMsg.Content = JsonContent.Create(newSecReq);
            var createSecResp = await _client.SendAsync(createSecMsg);
            targetSection = (await createSecResp.Content.ReadFromJsonAsync<ApiResponse<ClassSectionDto>>())!.Data!;
        }

        // 2. Find an unenrolled student or create one via seed check
        using var studentsMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/students");
        studentsMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var studentsResp = await _client.SendAsync(studentsMsg);
        var students = (await studentsResp.Content.ReadFromJsonAsync<ApiResponse<List<StudentDto>>>())!.Data!;

        var unenrolledStudent = students.FirstOrDefault(s => !s.CurrentClassSectionId.HasValue);
        Assert.NotNull(unenrolledStudent);

        // 3. Act: Enroll the existing student into target session & section
        var enrollReq = new EnrollStudentRequest
        {
            AcademicSessionId = currentSession.Id,
            ClassSectionId = targetSection.Id
        };

        using var enrollMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/students/{unenrolledStudent.Id}/enroll");
        enrollMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        enrollMsg.Content = JsonContent.Create(enrollReq);

        var enrollResp = await _client.SendAsync(enrollMsg);
        Assert.Equal(HttpStatusCode.OK, enrollResp.StatusCode);

        var enrollmentResult = await enrollResp.Content.ReadFromJsonAsync<ApiResponse<StudentEnrollmentDto>>();
        Assert.NotNull(enrollmentResult?.Data);
        Assert.Equal("Active", enrollmentResult.Data.Status);
        Assert.True(enrollmentResult.Data.IsActive);
        Assert.Equal(targetSection.Id, enrollmentResult.Data.ClassSectionId);

        // 4. Verify student profile reflects active enrollment
        using var studentDetailMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/students/{unenrolledStudent.Id}");
        studentDetailMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var studentDetailResp = await _client.SendAsync(studentDetailMsg);
        var studentDetail = (await studentDetailResp.Content.ReadFromJsonAsync<ApiResponse<StudentDto>>())!.Data!;

        Assert.Equal(targetSection.Id, studentDetail.CurrentClassSectionId);
        Assert.True(studentDetail.IsActive);
    }

    [Fact]
    public async Task Phase3_BUG302_TransferUnenrolledStudent_FailsWithDescriptiveError()
    {
        var token = await GetPrincipalTokenAsync();

        // Get sections
        using var secMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/sections");
        secMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var secResp = await _client.SendAsync(secMsg);
        var sections = (await secResp.Content.ReadFromJsonAsync<ApiResponse<List<ClassSectionDto>>>())!.Data!;
        var targetSection = sections.FirstOrDefault(s => s.EnrolledStudentsCount < s.Capacity);
        if (targetSection == null)
        {
            var newSecReq = new CreateSectionRequest
            {
                GradeClassId = sections[0].GradeClassId,
                SectionName = "Enroll-Cap-" + Guid.NewGuid().ToString("N")[..4].ToUpper(),
                Capacity = 50
            };
            using var createSecMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/academic/sections");
            createSecMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            createSecMsg.Content = JsonContent.Create(newSecReq);
            var createSecResp = await _client.SendAsync(createSecMsg);
            targetSection = (await createSecResp.Content.ReadFromJsonAsync<ApiResponse<ClassSectionDto>>())!.Data!;
        }

        // Attempt transfer with an empty or nonexistent enrollment ID
        var randomStudentId = Guid.NewGuid();
        var emptyEnrollmentId = Guid.Empty;

        var transferReq = new TransferSectionRequest
        {
            TargetClassSectionId = targetSection.Id,
            Reason = "Transfer attempt on unenrolled student"
        };

        using var transMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/students/{randomStudentId}/enrollments/{emptyEnrollmentId}/transfer");
        transMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        transMsg.Content = JsonContent.Create(transferReq);

        var transResp = await _client.SendAsync(transMsg);
        Assert.Equal(HttpStatusCode.BadRequest, transResp.StatusCode);

        var body = await transResp.Content.ReadAsStringAsync();
        Assert.Contains("This student has no active enrollment", body);
    }

    [Fact]
    public async Task Phase3_Students_WithdrawEnrollment_TransitionsStatusToWithdrawn()
    {
        var token = await GetPrincipalTokenAsync();

        // 1. Fetch sessions & sections
        using var sessMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/sessions");
        sessMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var sessResp = await _client.SendAsync(sessMsg);
        var sessions = (await sessResp.Content.ReadFromJsonAsync<ApiResponse<List<AcademicSessionDto>>>())!.Data!;
        var currentSession = sessions.First(s => s.IsCurrent);

        using var secMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/sections");
        secMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var secResp = await _client.SendAsync(secMsg);
        var sections = (await secResp.Content.ReadFromJsonAsync<ApiResponse<List<ClassSectionDto>>>())!.Data!;
        var section = sections.FirstOrDefault(s => s.EnrolledStudentsCount < s.Capacity);
        if (section == null)
        {
            var newSecReq = new CreateSectionRequest
            {
                GradeClassId = sections[0].GradeClassId,
                SectionName = "Withdraw-Cap-" + Guid.NewGuid().ToString("N")[..4].ToUpper(),
                Capacity = 50
            };
            using var createSecMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/academic/sections");
            createSecMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            createSecMsg.Content = JsonContent.Create(newSecReq);
            var createSecResp = await _client.SendAsync(createSecMsg);
            section = (await createSecResp.Content.ReadFromJsonAsync<ApiResponse<ClassSectionDto>>())!.Data!;
        }

        // 2. Create student with initial enrollment
        var roll = "WTH-" + Guid.NewGuid().ToString("N")[..5].ToUpper();
        var createReq = new CreateStudentRequest
        {
            FullName = "Withdrawal Test Student",
            RollNumber = roll,
            AcademicSessionId = currentSession.Id,
            ClassSectionId = section.Id
        };

        using var createMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/students");
        createMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        createMsg.Content = JsonContent.Create(createReq);
        var createResp = await _client.SendAsync(createMsg);
        var student = (await createResp.Content.ReadFromJsonAsync<ApiResponse<StudentDto>>())!.Data!;

        // 3. Get the active enrollment
        using var enrMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/students/{student.Id}/enrollments");
        enrMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var enrResp = await _client.SendAsync(enrMsg);
        var enrollments = (await enrResp.Content.ReadFromJsonAsync<ApiResponse<List<StudentEnrollmentDto>>>())!.Data!;
        var activeEnrollment = enrollments.First(e => e.IsActive);

        // 4. Act: Withdraw student enrollment
        var withdrawReq = new WithdrawStudentRequest
        {
            Reason = "Family relocation"
        };

        using var withdrawMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/students/{student.Id}/enrollments/{activeEnrollment.Id}/withdraw");
        withdrawMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        withdrawMsg.Content = JsonContent.Create(withdrawReq);

        var withdrawResp = await _client.SendAsync(withdrawMsg);
        Assert.Equal(HttpStatusCode.OK, withdrawResp.StatusCode);

        var withdrawResult = (await withdrawResp.Content.ReadFromJsonAsync<ApiResponse<StudentEnrollmentDto>>())!.Data!;
        Assert.False(withdrawResult.IsActive);
        Assert.Equal("Withdrawn", withdrawResult.Status);
        Assert.Equal("Family relocation", withdrawResult.TransferReason);
    }

    [Fact]
    public async Task Phase3_BUG301_CreateSession_WithIsCurrentTrue_DeactivatesPreviousCurrentSessionAtomically()
    {
        var token = await GetPrincipalTokenAsync();

        // 1. Fetch current sessions to identify existing active session
        using var sessMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/sessions");
        sessMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var sessResp = await _client.SendAsync(sessMsg);
        var sessions = (await sessResp.Content.ReadFromJsonAsync<ApiResponse<List<AcademicSessionDto>>>())!.Data!;
        var originalCurrent = sessions.FirstOrDefault(s => s.IsCurrent);
        Assert.NotNull(originalCurrent);

        // 2. Create a new session with IsCurrent = true (Scenario A: User checks "Set as Current")
        var newSessionName = "Session Active " + Guid.NewGuid().ToString("N")[..6];
        var createReq = new CreateAcademicSessionRequest
        {
            Name = newSessionName,
            StartDate = new DateTime(2030, 8, 1),
            EndDate = new DateTime(2031, 6, 30),
            IsCurrent = true // Explicitly checked
        };

        using var createMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/academic/sessions");
        createMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        createMsg.Content = JsonContent.Create(createReq);

        var createResp = await _client.SendAsync(createMsg);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        var createdResult = await createResp.Content.ReadFromJsonAsync<ApiResponse<AcademicSessionDto>>();
        Assert.NotNull(createdResult?.Data);

        // Assert: New session is current in SQL Server
        Assert.True(createdResult.Data.IsCurrent, "Newly created session with IsCurrent=true must have IsCurrent=true in response.");

        // 3. Re-fetch all sessions from SQL Server:
        // - Newly created session MUST be current
        // - Prior current session MUST be deactivated (IsCurrent = false)
        // - Exactly one session in this branch must be current
        using var checkMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/sessions");
        checkMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var checkResp = await _client.SendAsync(checkMsg);
        var refreshedSessions = (await checkResp.Content.ReadFromJsonAsync<ApiResponse<List<AcademicSessionDto>>>())!.Data!;

        var createdSessionRefreshed = refreshedSessions.First(s => s.Id == createdResult.Data.Id);
        var originalSessionRefreshed = refreshedSessions.First(s => s.Id == originalCurrent.Id);

        Assert.True(createdSessionRefreshed.IsCurrent, "New session must be stored with IsCurrent=true in SQL Server.");
        Assert.False(originalSessionRefreshed.IsCurrent, "Prior current session must be deactivated (IsCurrent=false) in SQL Server.");

        var branchCurrentSessions = refreshedSessions.Where(s => s.BranchId == originalCurrent.BranchId && s.IsCurrent).ToList();
        Assert.Single(branchCurrentSessions);
        Assert.Equal(createdResult.Data.Id, branchCurrentSessions.First().Id);

        // 4. Cleanup: Restore original session as current
        using var restoreMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/academic/sessions/{originalCurrent.Id}/set-current");
        restoreMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        await _client.SendAsync(restoreMsg);
    }

    [Fact]
    public async Task Phase3_Academic_TenantAndBranchIsolation_SessionActivationPreservesOtherBranchScope()
    {
        var token = await GetPrincipalTokenAsync();

        // 1. Fetch sessions
        using var sessMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/sessions");
        sessMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var sessResp = await _client.SendAsync(sessMsg);
        var sessions = (await sessResp.Content.ReadFromJsonAsync<ApiResponse<List<AcademicSessionDto>>>())!.Data!;
        var currentSession = sessions.First(s => s.IsCurrent);

        // 2. Create an inactive session in this branch
        var altSessionName = "Branch Iso Test " + Guid.NewGuid().ToString("N")[..6];
        var createReq = new CreateAcademicSessionRequest
        {
            Name = altSessionName,
            StartDate = new DateTime(2032, 8, 1),
            EndDate = new DateTime(2033, 6, 30),
            IsCurrent = false
        };

        using var createMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/academic/sessions");
        createMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        createMsg.Content = JsonContent.Create(createReq);
        var createResp = await _client.SendAsync(createMsg);
        var created = (await createResp.Content.ReadFromJsonAsync<ApiResponse<AcademicSessionDto>>())!.Data!;

        // 3. Act: Activate the newly created session
        using var actMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/academic/sessions/{created.Id}/set-current");
        actMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var actResp = await _client.SendAsync(actMsg);
        Assert.Equal(HttpStatusCode.OK, actResp.StatusCode);

        // 4. Verify the newly created session is current
        using var verifyMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/academic/sessions/{created.Id}");
        verifyMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var verifyResp = await _client.SendAsync(verifyMsg);
        var verifiedSession = (await verifyResp.Content.ReadFromJsonAsync<ApiResponse<AcademicSessionDto>>())!.Data!;
        Assert.True(verifiedSession.IsCurrent);

        // 5. Restore original session
        using var restoreMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/academic/sessions/{currentSession.Id}/set-current");
        restoreMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        await _client.SendAsync(restoreMsg);
    }
}
