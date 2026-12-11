using AnnualR.Models;

namespace AnnualR.Repositories;

public interface IPloEditRepository
{
    Task<Plo?> GetPloAsync(int ploId);
    Task<int> GetEditCountAsync(int ploId);
    Task<PloEditRequest?> GetUnusedApprovedRequestAsync(int ploId);
    Task<bool> HasPendingRequestAsync(int ploId);
    Task<PloEditRequest> CreateRequestAsync(int ploId, int userId, string reason);
    Task<PloEditRequest?> GetRequestAsync(int requestId);
    Task<List<PloEditRequest>> GetRequestsAsync(EditRequestStatus? status);
    Task SetRequestStatusAsync(int requestId, EditRequestStatus status);

    // Replaces the CLOs of a PLO, counts the edit, and uses up the approved request if there is one.
    Task ApplyEditAsync(int ploId, List<int> cloIds, int? usedRequestId);

    // The academic program of a department (null if it has none).
    Task<int?> GetProgramIdAsync(int departmentId);

    // Creates a new PLO with its CLOs. Creating a PLO is not counted as an edit.
    Task<Plo> CreatePloAsync(int programId, int ploNumber, string description, List<int> cloIds);
}

// TEMPORARY in-memory version. Replace it with a database version later
// (it needs an edit counter for each PLO and a table for the requests).
public class FakePloEditRepository : IPloEditRepository
{
    private static readonly object Gate = new();
    private static readonly Dictionary<int, int> EditCounts = new();
    private static readonly List<PloEditRequest> Requests = new();
    private static int _nextRequestId = 1;

    public Task<Plo?> GetPloAsync(int ploId) =>
        Task.FromResult(MockData.Plos.FirstOrDefault(p => p.PloId == ploId));

    public Task<int> GetEditCountAsync(int ploId)
    {
        lock (Gate)
        {
            return Task.FromResult(EditCounts.TryGetValue(ploId, out var count) ? count : 0);
        }
    }

    public Task<PloEditRequest?> GetUnusedApprovedRequestAsync(int ploId)
    {
        lock (Gate)
        {
            return Task.FromResult(Requests.FirstOrDefault(r =>
                r.PloId == ploId && r.Status == EditRequestStatus.Approved && !r.Used));
        }
    }

    public Task<bool> HasPendingRequestAsync(int ploId)
    {
        lock (Gate)
        {
            return Task.FromResult(Requests.Any(r =>
                r.PloId == ploId && r.Status == EditRequestStatus.Pending));
        }
    }

    public Task<PloEditRequest> CreateRequestAsync(int ploId, int userId, string reason)
    {
        lock (Gate)
        {
            var request = new PloEditRequest
            {
                RequestId = _nextRequestId++,
                PloId = ploId,
                RequestedByUserId = userId,
                Reason = reason
            };
            Requests.Add(request);
            return Task.FromResult(request);
        }
    }

    public Task<PloEditRequest?> GetRequestAsync(int requestId)
    {
        lock (Gate)
        {
            return Task.FromResult(Requests.FirstOrDefault(r => r.RequestId == requestId));
        }
    }

    public Task<List<PloEditRequest>> GetRequestsAsync(EditRequestStatus? status)
    {
        lock (Gate)
        {
            var list = Requests
                .Where(r => !status.HasValue || r.Status == status.Value)
                .OrderBy(r => r.RequestId)
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task SetRequestStatusAsync(int requestId, EditRequestStatus status)
    {
        lock (Gate)
        {
            var request = Requests.FirstOrDefault(r => r.RequestId == requestId);
            if (request != null)
                request.Status = status;
            return Task.CompletedTask;
        }
    }

    public Task ApplyEditAsync(int ploId, List<int> cloIds, int? usedRequestId)
    {
        lock (Gate)
        {
            // Remove the CLOs that are no longer part of the PLO.
            MockData.Mappings.RemoveAll(m => m.PloId == ploId && !cloIds.Contains(m.CloId));

            // Add the new CLOs with percentage 0. The doctor sets the percentage later.
            foreach (var cloId in cloIds)
            {
                if (!MockData.Mappings.Any(m => m.PloId == ploId && m.CloId == cloId))
                    MockData.Mappings.Add(new CloPloMapping { CloId = cloId, PloId = ploId, Weight = 0 });
            }

            EditCounts[ploId] = (EditCounts.TryGetValue(ploId, out var count) ? count : 0) + 1;

            if (usedRequestId.HasValue)
            {
                var request = Requests.FirstOrDefault(r => r.RequestId == usedRequestId.Value);
                if (request != null)
                    request.Used = true;
            }

            return Task.CompletedTask;
        }
    }

    public Task<int?> GetProgramIdAsync(int departmentId) =>
        Task.FromResult(MockData.Programs
            .Where(p => p.DepartmentId == departmentId)
            .Select(p => (int?)p.ProgramId)
            .FirstOrDefault());

    public Task<Plo> CreatePloAsync(int programId, int ploNumber, string description, List<int> cloIds)
    {
        lock (Gate)
        {
            var plo = new Plo
            {
                PloId = MockData.Plos.Any() ? MockData.Plos.Max(p => p.PloId) + 1 : 1,
                PloNumber = ploNumber,
                Description = description,
                ProgramId = programId
            };
            MockData.Plos.Add(plo);

            // New links start at percentage 0. The doctor sets the percentage later.
            foreach (var cloId in cloIds.Distinct())
                MockData.Mappings.Add(new CloPloMapping { CloId = cloId, PloId = plo.PloId, Weight = 0 });

            return Task.FromResult(plo);
        }
    }
}
