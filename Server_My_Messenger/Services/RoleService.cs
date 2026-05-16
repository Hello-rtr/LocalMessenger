using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Server_My_Messenger.Models;
using System.Data;
using System.Threading.Tasks;

namespace Server_My_Messenger.Services
{
    public class RoleService
    {
        private readonly LocalMessangerDbContext _context;

        public RoleService(LocalMessangerDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Получить все роли в виде плоского списка с ParentId (прямой родитель)
        /// </summary>
        public async Task<List<RoleNode>> GetRoleTreeAsync()
        {
            var roles = await _context.UserRoleInCompany.ToListAsync();
            var result = new List<RoleNode>();

            foreach (var role in roles)
            {
                // Находим прямого родителя (Depth = 1)
                var parent = await _context.RoleHierarchies
                    .Where(h => h.DescendantID == role.Id && h.Depth == 1)
                    .Select(h => h.AncestorID)
                    .FirstOrDefaultAsync();

                result.Add(new RoleNode
                {
                    Id = role.Id,
                    Name = role.RoleName,
                    ParentId = parent == 0 ? (int?)null : parent,
                    Depth = await GetRoleLevel(role.Id)
                });
            }
            return result;
        }

        public async Task<int> GetRoleLevel(int roleId)
        {
            var maxDepth = await _context.RoleHierarchies
                .Where(h => h.DescendantID == roleId)
                .MaxAsync(h => (int?)h.Depth) ?? 0;
            return maxDepth;
        }

        public async Task<int> CreateRootRoleAsync(string roleName, string description)
        {
            var outputParam = new SqlParameter("@NewRoleId", SqlDbType.Int) { Direction = ParameterDirection.Output };
            await _context.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_CreateRootRole @RoleName, @Description, @NewRoleId OUTPUT",
                new SqlParameter("@RoleName", SqlDbType.NVarChar, 40) { Value = roleName },
                new SqlParameter("@Description", string.IsNullOrEmpty(description) ? (object)DBNull.Value : description),
                outputParam);
            return (int)outputParam.Value;
        }

        public async Task<int> CreateChildRoleAsync(int parentRoleId, string roleName, string description)
        {
            var outputParam = new SqlParameter("@NewRoleId", SqlDbType.Int) { Direction = ParameterDirection.Output };
            await _context.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_CreateChildRole @ParentRoleId, @RoleName, @Description, @NewRoleId OUTPUT",
                new SqlParameter("@ParentRoleId", parentRoleId),
                new SqlParameter("@RoleName", SqlDbType.NVarChar, 40) { Value = roleName },
                new SqlParameter("@Description", string.IsNullOrEmpty(description) ? (object)DBNull.Value : description),
                outputParam);
            return (int)outputParam.Value;
        }

        public async Task MoveRoleSubtreeAsync(int movingRoleId, int newParentRoleId)
        {
            await _context.Database.ExecuteSqlRawAsync(
                "EXEC dbo.sp_MoveRoleSubtree @MovingRoleId, @NewParentRoleId",
                new SqlParameter("@MovingRoleId", movingRoleId),
                new SqlParameter("@NewParentRoleId", newParentRoleId));
        }

        public class RoleNode
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public int? ParentId { get; set; }
            public int Depth { get; set; }
        }
    }
}