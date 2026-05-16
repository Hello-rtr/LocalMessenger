using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Server_My_Messenger.Migrations
{
    /// <inheritdoc />
    public partial class AddActivedAndDescription : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChatTypes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Description = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatTypes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UserFiles",
                columns: table => new
                {
                    FileId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FileUrl = table.Column<string>(type: "char(8000)", unicode: false, fixedLength: true, maxLength: 8000, nullable: false),
                    FileName = table.Column<string>(type: "varchar(4000)", unicode: false, maxLength: 4000, nullable: false),
                    FileSize = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Files", x => x.FileId);
                });

            migrationBuilder.CreateTable(
                name: "UserRoleInCompany",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RoleName = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "getutcdate()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "getutcdate()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserRoleInCompany", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chats",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    ChatTypeId = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreateDate = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chats", x => x.id);
                    table.ForeignKey(
                        name: "FK_Chats_ChatTypes",
                        column: x => x.ChatTypeId,
                        principalTable: "ChatTypes",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Messages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Data = table.Column<string>(type: "varchar(4096)", unicode: false, maxLength: 4096, nullable: false),
                    FileId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Messages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Messages_Files",
                        column: x => x.FileId,
                        principalTable: "UserFiles",
                        principalColumn: "FileId");
                });

            migrationBuilder.CreateTable(
                name: "RoleHierarchy",
                columns: table => new
                {
                    AncestorID = table.Column<int>(type: "int", nullable: false),
                    DescendantID = table.Column<int>(type: "int", nullable: false),
                    Depth = table.Column<int>(type: "int", nullable: false),
                    UserRoleInCompanyId = table.Column<int>(type: "int", nullable: true),
                    UserRoleInCompanyId1 = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoleHierarchy", x => new { x.AncestorID, x.DescendantID });
                    table.ForeignKey(
                        name: "FK_RoleHierarchy_Ancestor",
                        column: x => x.AncestorID,
                        principalTable: "UserRoleInCompany",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RoleHierarchy_Descendant",
                        column: x => x.DescendantID,
                        principalTable: "UserRoleInCompany",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_RoleHierarchy_UserRoleInCompany_UserRoleInCompanyId",
                        column: x => x.UserRoleInCompanyId,
                        principalTable: "UserRoleInCompany",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_RoleHierarchy_UserRoleInCompany_UserRoleInCompanyId1",
                        column: x => x.UserRoleInCompanyId1,
                        principalTable: "UserRoleInCompany",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Login = table.Column<string>(type: "varchar(15)", unicode: false, maxLength: 15, nullable: false),
                    Password = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    SecondSurname = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Surname = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    RoleId = table.Column<int>(type: "int", nullable: false),
                    CreateDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DateOfLastActivity = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Status = table.Column<bool>(type: "bit", nullable: false),
                    AvatarImageId = table.Column<int>(type: "int", nullable: true),
                    Actived = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.id);
                    table.ForeignKey(
                        name: "FK_Users_UserFiles",
                        column: x => x.AvatarImageId,
                        principalTable: "UserFiles",
                        principalColumn: "FileId");
                    table.ForeignKey(
                        name: "FK_Users_UserRoles",
                        column: x => x.RoleId,
                        principalTable: "UserRoleInCompany",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MessageUserInChat",
                columns: table => new
                {
                    IdMessage = table.Column<int>(type: "int", nullable: false),
                    IdChat = table.Column<int>(type: "int", nullable: false),
                    IdUser = table.Column<int>(type: "int", nullable: false),
                    DateAndTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsRead = table.Column<bool>(type: "bit", nullable: false),
                    IsUpdate = table.Column<bool>(type: "bit", nullable: false),
                    IdMessagesReferred = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MessageUserInChat", x => new { x.IdMessage, x.IdChat, x.IdUser });
                    table.ForeignKey(
                        name: "FK_MessageUserInChat_Chats",
                        column: x => x.IdChat,
                        principalTable: "Chats",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_MessageUserInChat_Messages",
                        column: x => x.IdMessage,
                        principalTable: "Messages",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MessageUserInChat_Users",
                        column: x => x.IdUser,
                        principalTable: "Users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "UserInChat",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "int", nullable: false),
                    ChatId = table.Column<int>(type: "int", nullable: false),
                    DateOfEntry = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DateRelease = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NameRole = table.Column<string>(type: "varchar(4096)", unicode: false, maxLength: 4096, nullable: false),
                    SendingMessages = table.Column<bool>(type: "bit", nullable: false),
                    DeletingMessages = table.Column<bool>(type: "bit", nullable: false),
                    SendingMedia = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserInChat", x => new { x.UserId, x.ChatId });
                    table.ForeignKey(
                        name: "FK_UserInChat_Chats",
                        column: x => x.ChatId,
                        principalTable: "Chats",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_UserInChat_Users",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Chats_ChatTypeId",
                table: "Chats",
                column: "ChatTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Messages_FileId",
                table: "Messages",
                column: "FileId");

            migrationBuilder.CreateIndex(
                name: "IX_MessageUserInChat_IdChat",
                table: "MessageUserInChat",
                column: "IdChat");

            migrationBuilder.CreateIndex(
                name: "IX_MessageUserInChat_IdUser",
                table: "MessageUserInChat",
                column: "IdUser");

            migrationBuilder.CreateIndex(
                name: "IX_RoleHierarchy_DescendantID",
                table: "RoleHierarchy",
                column: "DescendantID");

            migrationBuilder.CreateIndex(
                name: "IX_RoleHierarchy_UserRoleInCompanyId",
                table: "RoleHierarchy",
                column: "UserRoleInCompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleHierarchy_UserRoleInCompanyId1",
                table: "RoleHierarchy",
                column: "UserRoleInCompanyId1");

            migrationBuilder.CreateIndex(
                name: "IX_UserInChat_ChatId",
                table: "UserInChat",
                column: "ChatId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_AvatarImageId",
                table: "Users",
                column: "AvatarImageId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_RoleId",
                table: "Users",
                column: "RoleId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MessageUserInChat");

            migrationBuilder.DropTable(
                name: "RoleHierarchy");

            migrationBuilder.DropTable(
                name: "UserInChat");

            migrationBuilder.DropTable(
                name: "Messages");

            migrationBuilder.DropTable(
                name: "Chats");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.DropTable(
                name: "ChatTypes");

            migrationBuilder.DropTable(
                name: "UserFiles");

            migrationBuilder.DropTable(
                name: "UserRoleInCompany");
        }
    }
}
