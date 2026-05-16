using Microsoft.EntityFrameworkCore;
using Server_My_Messenger.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Server_My_Messenger
{
    public class MessageService
    {
        private readonly LocalMessangerDbContext _context;
        public MessageService(LocalMessangerDbContext context) { _context = context; }

        public async Task<int> GetUnreadCountAsync(int userId, int chatId)
        {
            return await _context.MessageUserInChats
                .Where(muc => muc.IdChat == chatId && muc.IdUser != userId && !muc.IsRead)
                .CountAsync();
        }

        public async Task<List<MessageUserInChat>> GetUnreadMessagesAsync(int userId, int chatId, int limit = 20)
        {
            return await _context.MessageUserInChats
                .Where(muc => muc.IdChat == chatId && muc.IdUser != userId && !muc.IsRead)
                .Include(muc => muc.IdMessageNavigation)
                .Include(muc => muc.IdUserNavigation)
                .OrderByDescending(muc => muc.DateAndTime)
                .Take(limit)
                .OrderBy(muc => muc.DateAndTime)
                .ToListAsync();
        }

        public async Task<MessageUserInChat> SendMessageAsync(int chatId, int userId, string messageText, int? fileId = null, int? referredMessageId = null)
        {
            var message = new Message
            {
                Data = messageText,
                FileId = fileId   // <-- теперь сохраняется!
            };
            _context.Messages.Add(message);
            await _context.SaveChangesAsync();

            var messageInChat = new MessageUserInChat
            {
                IdMessage = message.Id,
                IdChat = chatId,
                IdUser = userId,
                DateAndTime = DateTime.Now,
                IsDeleted = false,
                IsRead = false,
                IsUpdate = false,
                IdMessagesReferred = referredMessageId
            };
            _context.MessageUserInChats.Add(messageInChat);
            await _context.SaveChangesAsync();

            return await _context.MessageUserInChats
                .Include(muc => muc.IdMessageNavigation)
                .Include(muc => muc.IdUserNavigation)
                .FirstOrDefaultAsync(muc => muc.IdMessage == message.Id && muc.IdChat == chatId && muc.IdUser == userId)
                ?? messageInChat;
        }

        public async Task<List<MessageUserInChat>> GetChatHistoryAsync(int chatId, int limit = 100)
        {
            return await _context.MessageUserInChats
                .Include(muc => muc.IdMessageNavigation)
                .Include(muc => muc.IdUserNavigation)
                .Include(muc => muc.IdChatNavigation)
                    .ThenInclude(c => c.ChatType)
                .Where(muc => muc.IdChat == chatId)
                .OrderByDescending(muc => muc.DateAndTime)
                .Take(limit)
                .OrderBy(muc => muc.DateAndTime)
                .ToListAsync();
        }

        // Добавить метод в класс MessageService
        public async Task<MessageUserInChat?> UpdateMessageAsync(int messageId, int chatId, int userId, string newContent)
        {
            // Находим запись MessageUserInChat
            var messageEntry = await _context.MessageUserInChats
                .Include(m => m.IdMessageNavigation)
                .Include(m => m.IdUserNavigation)
                .FirstOrDefaultAsync(m => m.IdMessage == messageId && m.IdChat == chatId && m.IdUser == userId);

            if (messageEntry == null)
                return null;

            // Обновляем текст в связанной таблице Messages
            if (messageEntry.IdMessageNavigation != null)
            {
                messageEntry.IdMessageNavigation.Data = newContent;
                messageEntry.IsUpdate = true;
                messageEntry.DateAndTime = DateTime.Now; // опционально: обновляем время последнего изменения
                await _context.SaveChangesAsync();
            }

            return messageEntry;
        }

        public async Task<MessageUserInChat?> GetMessageWithDetailsAsync(int messageId, int chatId)
        {
            return await _context.MessageUserInChats
                .Include(m => m.IdMessageNavigation)
                .Include(m => m.IdUserNavigation)
                .FirstOrDefaultAsync(m => m.IdMessage == messageId && m.IdChat == chatId);
        }

        public async Task<MessageUserInChat?> MarkMessageAsReadAsync(int messageId, int readerUserId)
        {
            var entries = await _context.MessageUserInChats
                .Where(muc => muc.IdMessage == messageId)
                .ToListAsync();
            foreach (var entry in entries)
            {
                if (!entry.IsRead)
                {
                    entry.IsRead = true;
                }
            }
            if (entries.Count > 0)
                await _context.SaveChangesAsync();

            return await _context.MessageUserInChats
                .Include(muc => muc.IdMessageNavigation)
                .Include(muc => muc.IdUserNavigation)
                .FirstOrDefaultAsync(muc => muc.IdMessage == messageId);
        }

        public async Task<List<MessageUserInChat>> MarkAllMessagesAsReadAsync(int chatId, int readerUserId)
        {
            var messages = await _context.MessageUserInChats
                .Where(muc => muc.IdChat == chatId && muc.IdUser != readerUserId && !muc.IsRead)
                .Include(muc => muc.IdMessageNavigation)
                .Include(muc => muc.IdUserNavigation)
                .Include(muc => muc.IdChatNavigation)
                .ToListAsync();
            foreach (var msg in messages)
            {
                msg.IsRead = true;
            }
            await _context.SaveChangesAsync();
            return messages;
        }

        public async Task<List<MessageUserInChat>> GetMessagesWithDetailsAsync(List<int> messageIds)
        {
            return await _context.MessageUserInChats
                .Include(m => m.IdMessageNavigation)
                .Include(m => m.IdUserNavigation)
                .Include(m => m.IdChatNavigation)
                .Where(m => messageIds.Contains(m.IdMessage))
                .ToListAsync();
        }
    }
}