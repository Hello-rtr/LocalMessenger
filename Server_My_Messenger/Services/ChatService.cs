using Microsoft.EntityFrameworkCore;
using Server_My_Messenger.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Server_My_Messenger
{
    public class ChatService
    {
        private readonly LocalMessangerDbContext _context;
        public ChatService(LocalMessangerDbContext context) { _context = context; }

        public async Task<Chat> CreateChatAsync(string name, int chatTypeId, int creatorId)
        {
            var existingChat = await _context.Chats
                .FirstOrDefaultAsync(c => c.Name == name && c.ChatTypeId == chatTypeId);
            if (existingChat != null)
                throw new InvalidOperationException($"Чат с названием '{name}' уже существует");

            var chat = new Chat
            {
                Name = name.Trim(),
                ChatTypeId = chatTypeId,
                CreateDate = DateOnly.FromDateTime(DateTime.Now)
            };
            _context.Chats.Add(chat);
            await _context.SaveChangesAsync();

            // Добавляем создателя с правами администратора
            var userInChat = new UserInChat
            {
                UserId = creatorId,
                ChatId = chat.Id,
                DateOfEntry = DateTime.Now,
                NameRole = "Administrator",
                SendingMessages = true,
                DeletingMessages = true,
                SendingMedia = true
            };
            _context.UserInChats.Add(userInChat);
            await _context.SaveChangesAsync();

            return chat;
        }

        public async Task<Chat?> CreatePrivateChatAsync(int user1Id, int user2Id)
        {
            var user1 = await _context.Users.FindAsync(user1Id);
            var user2 = await _context.Users.FindAsync(user2Id);
            if (user1 == null || user2 == null) return null;

            var chat = new Chat
            {
                Name = $"Приватный: {user1.Name} и {user2.Name}",
                ChatTypeId = 2,
                CreateDate = DateOnly.FromDateTime(DateTime.Now)
            };
            _context.Chats.Add(chat);
            await _context.SaveChangesAsync();

            var memberEntry = new UserInChat
            {
                UserId = user1Id,
                ChatId = chat.Id,
                DateOfEntry = DateTime.Now,
                NameRole = "Member",
                SendingMessages = true,
                DeletingMessages = false,
                SendingMedia = true
            };
            var memberEntry2 = new UserInChat
            {
                UserId = user2Id,
                ChatId = chat.Id,
                DateOfEntry = DateTime.Now,
                NameRole = "Member",
                SendingMessages = true,
                DeletingMessages = false,
                SendingMedia = true
            };
            _context.UserInChats.AddRange(memberEntry, memberEntry2);
            await _context.SaveChangesAsync();
            return chat;
        }

        public async Task<UserInChat?> AddUserToChatAsync(int userId, int chatId, string roleName = "Member",
            bool canSendMessages = true, bool canDeleteMessages = false, bool canSendMedia = true)
        {
            var existing = await _context.UserInChats
                .FirstOrDefaultAsync(uc => uc.UserId == userId && uc.ChatId == chatId);
            if (existing != null)
            {
                if (existing.DateRelease == null)
                    return existing; // уже в чате
                // Восстановить членство
                existing.DateRelease = null;
                existing.DateOfEntry = DateTime.Now;
                existing.NameRole = roleName;
                existing.SendingMessages = canSendMessages;
                existing.DeletingMessages = canDeleteMessages;
                existing.SendingMedia = canSendMedia;
                await _context.SaveChangesAsync();
                return existing;
            }

            var userInChat = new UserInChat
            {
                UserId = userId,
                ChatId = chatId,
                DateOfEntry = DateTime.Now,
                NameRole = roleName,
                SendingMessages = canSendMessages,
                DeletingMessages = canDeleteMessages,
                SendingMedia = canSendMedia
            };
            _context.UserInChats.Add(userInChat);
            await _context.SaveChangesAsync();
            return userInChat;
        }

        public async Task<bool> RemoveUserFromChatAsync(int userId, int chatId)
        {
            var userInChat = await _context.UserInChats
                .FirstOrDefaultAsync(uc => uc.UserId == userId && uc.ChatId == chatId && uc.DateRelease == null);
            if (userInChat != null)
            {
                userInChat.DateRelease = DateTime.Now;
                await _context.SaveChangesAsync();
                return true;
            }
            return false;
        }

        public async Task KickUserFromAllChatsAsync(int userId)
        {
            var memberships = await _context.UserInChats
                .Where(uc => uc.UserId == userId && uc.DateRelease == null)
                .ToListAsync();
            foreach (var membership in memberships)
            {
                membership.DateRelease = DateTime.Now;
            }
            await _context.SaveChangesAsync();
        }

        public async Task<List<Chat>> GetAllChatsAsync()
        {
            return await _context.Chats
                .Include(c => c.ChatType)
                .ToListAsync();
        }

        public async Task<List<Chat>> GetUserChatsAsync(int userId)
        {
            return await _context.UserInChats
                .Where(uc => uc.UserId == userId && uc.DateRelease == null)
                .Include(uc => uc.Chat)
                    .ThenInclude(c => c.ChatType)
                .Select(uc => uc.Chat)
                .ToListAsync();
        }

        public async Task<List<UserInChat>> GetChatUsersAsync(int chatId)
        {
            return await _context.UserInChats
                .Where(uc => uc.ChatId == chatId && uc.DateRelease == null)
                .Include(uc => uc.User)
                    .ThenInclude(u => u.Role)
                .ToListAsync();
        }

        public async Task<bool> UpdateUserRoleAsync(int userId, int chatId, string newRoleName,
            bool? canSendMessages = null, bool? canDeleteMessages = null, bool? canSendMedia = null)
        {
            var userInChat = await _context.UserInChats
                .FirstOrDefaultAsync(uc => uc.UserId == userId && uc.ChatId == chatId && uc.DateRelease == null);
            if (userInChat == null) return false;

            userInChat.NameRole = newRoleName;
            if (canSendMessages.HasValue) userInChat.SendingMessages = canSendMessages.Value;
            if (canDeleteMessages.HasValue) userInChat.DeletingMessages = canDeleteMessages.Value;
            if (canSendMedia.HasValue) userInChat.SendingMedia = canSendMedia.Value;

            await _context.SaveChangesAsync();
            return true;
        }
    }
}