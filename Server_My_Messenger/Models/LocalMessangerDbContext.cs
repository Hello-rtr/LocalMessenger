using Microsoft.EntityFrameworkCore;
using Server_My_Messenger.Models;
using System;

namespace Server_My_Messenger.Models
{
    public partial class LocalMessangerDbContext : DbContext
    {
        public LocalMessangerDbContext() { }
        public LocalMessangerDbContext(DbContextOptions<LocalMessangerDbContext> options) : base(options) { }

        public virtual DbSet<Chat> Chats { get; set; }
        public virtual DbSet<ChatType> ChatTypes { get; set; }
        public virtual DbSet<Message> Messages { get; set; }
        public virtual DbSet<MessageUserInChat> MessageUserInChats { get; set; }
        public virtual DbSet<User> Users { get; set; }
        public virtual DbSet<UserInChat> UserInChats { get; set; }
        public virtual DbSet<UserRoleInCompany> UserRoleInCompany { get; set; }
        public virtual DbSet<RoleHierarchy> RoleHierarchies { get; set; }
        public virtual DbSet<UserFile> UserFiles { get; set; }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            if (!optionsBuilder.IsConfigured)
            {
#warning To protect potentially sensitive information in your connection string, you should move it out of source code.
                optionsBuilder.UseSqlServer("Server=HELLO\\HELLOSQL;Database=Messenger_DB_Release;Trusted_Connection=True;TrustServerCertificate=true;");
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Chat>(entity =>
            {
                entity.ToTable("Chats");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasColumnName("id");
                entity.Property(e => e.Name).HasMaxLength(50).IsUnicode(false);
                entity.HasOne(d => d.ChatType).WithMany(p => p.Chats)
                    .HasForeignKey(d => d.ChatTypeId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Chats_ChatTypes");
            });

            modelBuilder.Entity<ChatType>(entity =>
            {
                entity.ToTable("ChatTypes");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Name).HasMaxLength(20).IsUnicode(false);
                entity.Property(e => e.Description).HasMaxLength(50).IsUnicode(false);
            });

            modelBuilder.Entity<Message>(entity =>
            {
                entity.ToTable("Messages");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Data).HasMaxLength(4096).IsUnicode(false);
                entity.HasOne(d => d.File)
                    .WithMany(p => p.Messages)
                    .HasForeignKey(d => d.FileId)
                    .HasConstraintName("FK_Messages_Files");
            });

            modelBuilder.Entity<MessageUserInChat>(entity =>
            {
                entity.ToTable("MessageUserInChat");
                entity.HasKey(e => new { e.IdMessage, e.IdChat, e.IdUser });

                entity.Property(e => e.DateAndTime).HasColumnType("datetime2");
                entity.HasOne(d => d.IdMessageNavigation).WithMany(p => p.MessageUserInChats)
                    .HasForeignKey(d => d.IdMessage)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_MessageUserInChat_Messages");

                entity.HasOne(d => d.IdChatNavigation).WithMany(p => p.MessageUserInChats)
                    .HasForeignKey(d => d.IdChat)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_MessageUserInChat_Chats");

                entity.HasOne(d => d.IdUserNavigation).WithMany(p => p.MessageUserInChats)
                    .HasForeignKey(d => d.IdUser)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_MessageUserInChat_Users");
            });

            modelBuilder.Entity<User>(entity =>
            {
                entity.ToTable("Users");
                entity.HasKey(e => e.Id).HasName("PK_Users");
                entity.Property(e => e.Id).HasColumnName("id");
                entity.Property(e => e.Login).HasMaxLength(15).IsUnicode(false);
                entity.Property(e => e.Password).HasMaxLength(20).IsUnicode(false);
                entity.Property(e => e.Name).HasMaxLength(20).IsUnicode(false);
                entity.Property(e => e.SecondSurname).HasMaxLength(20).IsUnicode(false);
                entity.Property(e => e.Surname).HasMaxLength(20).IsUnicode(false);
                entity.HasOne(d => d.Role).WithMany(p => p.Users)
                    .HasForeignKey(d => d.RoleId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Users_UserRoles");

                entity.HasOne(d => d.AvatarImage)
                    .WithMany(p => p.Users)
                    .HasForeignKey(d => d.AvatarImageId)
                    .HasConstraintName("FK_Users_UserFiles");
            });

            modelBuilder.Entity<UserInChat>(entity =>
            {
                entity.ToTable("UserInChat");
                entity.HasKey(e => new { e.UserId, e.ChatId });
                entity.Property(e => e.NameRole).HasMaxLength(4096).IsUnicode(false);
                entity.Property(e => e.DateOfEntry).HasColumnType("datetime2");
                entity.Property(e => e.DateRelease).HasColumnType("datetime2");

                entity.HasOne(d => d.Chat).WithMany(p => p.UserInChats)
                    .HasForeignKey(d => d.ChatId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_UserInChat_Chats");

                entity.HasOne(d => d.User).WithMany(p => p.UserInChats)
                    .HasForeignKey(d => d.UserId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_UserInChat_Users");
            });

            modelBuilder.Entity<UserRoleInCompany>(entity =>
            {
                entity.ToTable("UserRoleInCompany");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.RoleName).HasMaxLength(40).IsRequired();
                entity.Property(e => e.Description).HasMaxLength(200);
                entity.Property(e => e.IsActive).HasDefaultValue(true);
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("getutcdate()");
                entity.Property(e => e.UpdatedAt).HasDefaultValueSql("getutcdate()");
            });

            modelBuilder.Entity<RoleHierarchy>(entity =>
            {
                entity.ToTable("RoleHierarchy");
                entity.HasKey(e => new { e.AncestorID, e.DescendantID });

                entity.HasOne(d => d.Ancestor).WithMany(p => p.DescendantRoles)
                    .HasForeignKey(d => d.AncestorID)
                    .OnDelete(DeleteBehavior.Cascade)
                    .HasConstraintName("FK_RoleHierarchy_Ancestor");

                entity.HasOne(d => d.Descendant).WithMany(p => p.AncestorRoles)
                    .HasForeignKey(d => d.DescendantID)
                    .OnDelete(DeleteBehavior.ClientCascade)
                    .HasConstraintName("FK_RoleHierarchy_Descendant");
            });

            modelBuilder.Entity<UserFile>(entity =>
            {
                entity.ToTable("UserFiles");
                entity.HasKey(e => e.FileId).HasName("PK_Files");
                entity.Property(e => e.FileUrl).HasMaxLength(8000).IsFixedLength().IsUnicode(false);
                entity.Property(e => e.FileName).HasMaxLength(4000).IsUnicode(false);
            });
        }
    }
}