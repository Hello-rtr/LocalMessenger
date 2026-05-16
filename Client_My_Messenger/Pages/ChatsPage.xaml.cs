using Client_My_Messenger.Dialogs;
using Client_My_Messenger.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.WebSockets;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Client_My_Messenger.Pages
{
    public partial class ChatsPage : Page, INotifyPropertyChanged
    {
        // ============================================================================================================
        // ПОЛЯ И ЗАВИСИМОСТИ
        // ============================================================================================================
        #region Поля и зависимости
        private ClientWebSocket _ws;
        private CancellationTokenSource _cts;
        private User _currentUser;
        private string _downloadFolder;
        private Task _receiveTask;
        private CancellationTokenSource _receiveCts;
        private FileAttachment _pendingFile;
        private string _pendingFilePath;

        // UI-таймер (в данный момент не задействован, оставлен для будущих нужд)
        private DispatcherTimer _uiTimer;

        // Кэш непрочитанных сообщений
        private Dictionary<int, int> _unreadCounts = new();
        private Dictionary<int, List<int>> _readMessageIds = new();
        private Dictionary<int, DateTime> _chatLastSeen = new();

        // Состояние выбора чата
        private bool _isSelectingChat;
        private HashSet<int> _displayedChatIds = new();
        private bool _isGlobalSearchMode;

        // Правая панель: участники / добавление
        private bool _isUserPanelVisible;
        private string _userSearchText;
        private ObservableCollection<SearchResult> _userSearchResults = new();
        private SearchResult _selectedUserSearchResult;
        private string _userSearchStatus;
        private bool _isAddingUser;



        // Статическая ссылка на текущий экземпляр (используется диалогами)
        public static ChatsPage Instance { get; private set; }

        // События
        public event PropertyChangedEventHandler PropertyChanged;
        public event EventHandler<JsonElement> MessageReceived;
        #endregion

        // ============================================================================================================
        // КОЛЛЕКЦИИ И СВОЙСТВА ИНТЕРФЕЙСА
        // ============================================================================================================
        #region Коллекции и свойства интерфейса

        private ObservableCollection<Chat> _availableChats = new();
        public ObservableCollection<Chat> AvailableChats
        {
            get => _availableChats;
            set { _availableChats = value ?? new(); NotifyPropertyChanged(); FilterChats(); }
        }

        private ObservableCollection<Chat> _filteredChats = new();
        public ObservableCollection<Chat> FilteredChats
        {
            get => _filteredChats;
            set { _filteredChats = value ?? new(); NotifyPropertyChanged(); }
        }

        private ObservableCollection<SearchResult> _searchResults = new();
        public ObservableCollection<SearchResult> SearchResults
        {
            get => _searchResults;
            set { _searchResults = value ?? new(); NotifyPropertyChanged(); NotifyPropertyChanged(nameof(CurrentItems)); }
        }

        private object _selectedItem;
        public object SelectedItem
        {
            get => _selectedItem;
            set
            {
                if (_selectedItem == value || _isSelectingChat) return;
                _selectedItem = value;
                NotifyPropertyChanged();
                if (value is Chat chat) SelectedChat = chat;
                else if (value is SearchResult search) HandleSearchResultSelection(search);
            }
        }

        private Chat _selectedChat;
        public Chat SelectedChat
        {
            get => _selectedChat;
            set
            {
                if (_selectedChat == value || _isSelectingChat) return;
                _selectedChat = value;
                NotifyPropertyChanged();
                NotifyPropertyChanged(nameof(ChatTitle));
                NotifyPropertyChanged(nameof(IsChatSelected));
                NotifyPropertyChanged(nameof(IsChatMember));
                CommandManager.InvalidateRequerySuggested();  // <--- добавьте эту строку
                if (value != null) _ = SelectChatAsync(value.Id);
            }
        }

        private ObservableCollection<MessageUserInChat> _messageHistory = new();
        public ObservableCollection<MessageUserInChat> MessageHistory
        {
            get => _messageHistory;
            set { _messageHistory = value ?? new(); NotifyPropertyChanged(); }
        }

        private string _currentMessage;
        public string CurrentMessage
        {
            get => _currentMessage;
            set { _currentMessage = value; NotifyPropertyChanged(); CommandManager.InvalidateRequerySuggested(); }
        }

        private string _searchText;
        public string SearchText
        {
            get => _searchText;
            set
            {
                _searchText = value;
                NotifyPropertyChanged();
                if (!_isGlobalSearchMode) FilterChats();
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public object CurrentItems => _isGlobalSearchMode ? (object)SearchResults : FilteredChats;

        public bool IsGlobalSearchMode
        {
            get => _isGlobalSearchMode;
            set
            {
                if (_isGlobalSearchMode == value) return;
                _isGlobalSearchMode = value;
                NotifyPropertyChanged();
                NotifyPropertyChanged(nameof(CurrentItems));
                NotifyPropertyChanged(nameof(SearchInfo));
                if (value && !string.IsNullOrWhiteSpace(_searchText)) _ = GlobalSearchAsync();
                else if (!value) { ClearSearchResults(); FilterChats(); }
            }
        }

        public string SearchInfo => _isGlobalSearchMode
            ? $"Глобальный поиск: {_searchText}"
            : "Локальный поиск в ваших чатах";

        public string ChatTitle => SelectedChat?.Name ?? "Выберите чат";
        public bool IsChatSelected => SelectedChat != null;
        public string UserName => _currentUser?.FullName ?? "Пользователь";
        public bool IsAdmin => _currentUser?.RoleId == 1;
        public bool IsChatMember
        {
            get
            {
                bool result = SelectedChat?.IsJoined == true;
                Debug.WriteLine($"[IsChatMember] SelectedChat={SelectedChat?.Name}, IsJoined={SelectedChat?.IsJoined}, result={result}");
                return result;
            }
        }

        // ------------------------ Правая панель ------------------------
        public bool IsUserPanelVisible
        {
            get => _isUserPanelVisible;
            set
            {
                _isUserPanelVisible = value;
                NotifyPropertyChanged();
                if (value && SelectedChat != null)
                {
                    UserSearchText = "";
                    UserSearchResults?.Clear();
                    UserSearchStatus = "";
                }
            }
        }

        public string UserSearchText
        {
            get => _userSearchText;
            set { _userSearchText = value; NotifyPropertyChanged(); }
        }

        public ObservableCollection<SearchResult> UserSearchResults
        {
            get => _userSearchResults;
            set { _userSearchResults = value ?? new(); NotifyPropertyChanged(); }
        }

        public SearchResult SelectedUserSearchResult
        {
            get => _selectedUserSearchResult;
            set
            {
                if (_selectedUserSearchResult == value) return;
                _selectedUserSearchResult = value;
                NotifyPropertyChanged();
                if (value != null && SelectedChat != null)
                {
                    _ = AddUserToChatAsync(value.Id);
                    SelectedUserSearchResult = null;
                }
            }
        }

        public string UserSearchStatus
        {
            get => _userSearchStatus;
            set { _userSearchStatus = value; NotifyPropertyChanged(); }
        }

        private ObservableCollection<ChatParticipantViewModel> _chatParticipants = new();
        public ObservableCollection<ChatParticipantViewModel> ChatParticipants
        {
            get => _chatParticipants;
            set { _chatParticipants = value; NotifyPropertyChanged(); }
        }

        public bool IsAddingUser
        {
            get => _isAddingUser;
            set { _isAddingUser = value; NotifyPropertyChanged(); }
        }

        // ------------------------ Ответ на сообщение ------------------------
        // Ответ на сообщение
        private MessageUserInChat? _replyingToMessage;
        public MessageUserInChat? ReplyingToMessage
        {
            get => _replyingToMessage;
            set
            {
                if (_replyingToMessage == value) return;
                _replyingToMessage = value;
                NotifyPropertyChanged();
                NotifyPropertyChanged(nameof(IsReplying));
                NotifyPropertyChanged(nameof(ReplyingPreview));
                // Принудительно обновляем UI, чтобы панель ответа появилась/скрылась
                RefreshMessagesDisplay();
            }
        }

        public bool IsReplying => ReplyingToMessage != null;
        public string ReplyingPreview => ReplyingToMessage != null
            ? $"↩ {ReplyingToMessage.User?.Name}: {(ReplyingToMessage.Message?.Data?.Length > 30 ? ReplyingToMessage.Message.Data[..30] + "…" : ReplyingToMessage.Message?.Data)}"
            : "";

        public FileAttachment PendingFile
        {
            get => _pendingFile;
            set { _pendingFile = value; NotifyPropertyChanged(); NotifyPropertyChanged(nameof(IsFilePending)); }
        }

        public bool IsFilePending => PendingFile != null;
        public string PendingFileName => PendingFile?.FileName ?? "";
        public string PendingFileSize => PendingFile?.SizeDisplay ?? "";

        public ICommand CancelPendingFileCommand => _cancelPendingFileCommand ??= new RelayCommand(() => PendingFile = null);
        private ICommand _cancelPendingFileCommand;
        #endregion

        // ============================================================================================================
        // КОМАНДЫ
        // ============================================================================================================
        #region Команды
        public ICommand ToggleActionsCommand => _toggleActionsCommand ??= new RelayCommand<MessageUserInChat>(msg => ToggleActions(msg));
        private ICommand _toggleActionsCommand;

        public ICommand HideActionsCommand => _hideActionsCommand ??= new RelayCommand<MessageUserInChat>(msg => HideActions(msg));
        private ICommand _hideActionsCommand;

        public ICommand ReplyCommand => _replyCommand ??= new RelayCommand<MessageUserInChat>(msg => ReplyingToMessage = msg);
        private ICommand _replyCommand;

        public ICommand SaveEditedMessageCommand => _saveEditedMessageCommand ??= new RelayCommand<int>(async (id) => await SaveEditedMessageAsync(id));
        private ICommand _saveEditedMessageCommand;

        public ICommand CancelEditMessageCommand => _cancelEditMessageCommand ??= new RelayCommand<int>((id) => CancelEditMessage(id));
        private ICommand _cancelEditMessageCommand;
        public ICommand EditMessageCommand => _editMessageCommand ??= new RelayCommand<int>(async (id) => await EditMessageAsync(id));
        private ICommand _editMessageCommand;
        public ICommand SendMessageCommand => _sendMessageCommand ??= new RelayCommand(
            async () => await SendMessageAsync(),
            () => !string.IsNullOrWhiteSpace(CurrentMessage) && IsChatSelected);
        private ICommand _sendMessageCommand;

        public ICommand ExecuteSearchCommand => _executeSearchCommand ??= new RelayCommand(
            async () => await ExecuteSearchAsync(),
            () => !string.IsNullOrWhiteSpace(SearchText));
        private ICommand _executeSearchCommand;

        public ICommand CreateChatCommand => _createChatCommand ??= new RelayCommand(ShowCreateChatDialog);
        private ICommand _createChatCommand;

        public ICommand LeaveChatCommand => _leaveChatCommand ??= new RelayCommand(
            async () => { if (SelectedChat != null) await LeaveChatAsync(SelectedChat.Id); },
            () => IsChatSelected && IsChatMember);
        private ICommand _leaveChatCommand;

        public ICommand AttachFileCommand => _attachFileCommand ??= new RelayCommand(
            async () => await AttachFileAsync(),
            () => IsChatSelected && _currentUser != null);
        private ICommand _attachFileCommand;

        public ICommand DownloadFileCommand => _downloadFileCommand ??= new RelayCommand<int>(async (id) => await DownloadFileAsync(id));
        private ICommand _downloadFileCommand;

        public ICommand DeleteMessageCommand => _deleteMessageCommand ??= new RelayCommand<int>(async (id) => await DeleteMessageAsync(id));
        private ICommand _deleteMessageCommand;

        public ICommand ForwardMessageCommand => _forwardMessageCommand ??= new RelayCommand<int>(async (id) => await ForwardMessageAsync(id));
        private ICommand _forwardMessageCommand;

        public ICommand RestoreMessageCommand => _restoreMessageCommand ??= new RelayCommand<int>(async (id) => await RestoreMessageAsync(id));
        private ICommand _restoreMessageCommand;

        public ICommand ToggleUserPanelCommand => _toggleUserPanelCommand ??= new RelayCommand(
            () => IsUserPanelVisible = !IsUserPanelVisible,
            () => IsChatSelected);
        private ICommand _toggleUserPanelCommand;

        public ICommand SearchUsersCommand => _searchUsersCommand ??= new RelayCommand(
            async () => await SearchUsersAsync(),
            () => IsChatSelected && !string.IsNullOrWhiteSpace(UserSearchText));
        private ICommand _searchUsersCommand;

        public ICommand AddUserToChatCommand => _addUserToChatCommand ??= new RelayCommand(
            async () => await AddUserToChatAsync(SelectedUserSearchResult?.Id ?? 0),
            () => IsChatSelected && SelectedUserSearchResult != null);
        private ICommand _addUserToChatCommand;

        public ICommand ToggleAddUserPanelCommand => new RelayCommand(
            () => { Debug.WriteLine("ToggleAddUserPanelCommand executed"); IsAddingUser = !IsAddingUser; },
            () => { Debug.WriteLine($"ToggleAddUserPanelCommand CanExecute = {IsChatSelected && IsChatMember}"); return IsChatSelected && IsChatMember; });
        #endregion

        // ============================================================================================================
        // КОНСТРУКТОР И ИНИЦИАЛИЗАЦИЯ
        // ============================================================================================================
        #region Конструктор и инициализация
        public ChatsPage()
        {
            Instance = this;
            InitializeComponent();
            try
            {
                _ws = AutorizationPage.ws;
                _cts = AutorizationPage.cts;
                _currentUser = AutorizationPage.currentUser;
                _receiveCts = new CancellationTokenSource();
                _downloadFolder = AppSettings.Load().DownloadFolder;

                DataContext = this;

                // Таймер для фоновых UI-задач (пока не используется)
                _uiTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
                _uiTimer.Tick += (_, _) => ProcessUIActions();
                _uiTimer.Start();

                Loaded += async (_, _) =>
                {
                    _receiveTask = Task.Run(() => ReceiveMessagesAsync(_receiveCts.Token));
                    await LoadAvailableChatsAsync();
                };

                Unloaded += (_, _) =>
                {
                    _uiTimer.Stop();
                    _receiveCts?.Cancel();
                    try { _receiveTask?.Wait(TimeSpan.FromSeconds(2)); } catch { }
                };
            }
            catch (Exception ex) { Debug.WriteLine($"[ChatsPage] Инициализация: {ex.Message}"); }
        }
        #endregion

        // ============================================================================================================
        // ПРИЁМ И МАРШРУТИЗАЦИЯ СООБЩЕНИЙ ОТ СЕРВЕРА
        // ============================================================================================================
        #region Приём и маршрутизация сообщений
        private async Task ReceiveMessagesAsync(CancellationToken cancellationToken)
        {
            Debug.WriteLine("[ChatsPage] Запущен приём сообщений");
            while (!cancellationToken.IsCancellationRequested && _ws.State == WebSocketState.Open)
            {
                try
                {
                    var message = await GlobalMetods.ReceiveJsonAsync(_ws, _cts);
                    if (string.IsNullOrEmpty(message))
                    {
                        if (message == null) break;
                        continue;
                    }
                    await ProcessIncomingMessageAsync(message);
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[ChatsPage] Ошибка приёма: {ex.Message}");
                    if (!cancellationToken.IsCancellationRequested) await Task.Delay(1000);
                }
            }
            Debug.WriteLine("[ChatsPage] Приём сообщений завершён");
        }

        public async Task ProcessIncomingMessageAsync(string message)
        {
            try
            {
                using var doc = JsonDocument.Parse(message);
                var root = doc.RootElement;
                MessageReceived?.Invoke(this, root);
                if (root.TryGetProperty("type", out var typeProp))
                {
                    var type = typeProp.GetString();
                    Debug.WriteLine($"[ChatsPage] Тип сообщения: {type}");
                    await ProcessMessageByTypeAsync(root, type);
                }
            }
            catch (Exception ex) { Debug.WriteLine($"[ChatsPage] Ошибка обработки сообщения: {ex.Message}"); }
        }

        private async Task ProcessMessageByTypeAsync(JsonElement root, string type)
        {
            switch (type)
            {
                case "CHAT_LIST": await ProcessChatListUpdateAsync(root); break;
                case "CHAT_SELECTED": await ProcessChatSelectedAsync(root); break;
                case "MESSAGE_HISTORY": await ProcessMessageHistoryUpdateAsync(root); break;
                case "NEW_MESSAGE": await ProcessNewMessageAsync(root); break;
                case "CHAT_CREATED_AND_INVITED": await ProcessChatCreatedAndInvitedAsync(root); break;
                case "CHAT_CREATED_WITH_USER": await ProcessChatCreatedWithUserAsync(root); break;
                case "CHAT_CREATED": await ProcessChatCreatedAsync(root); break;
                case "PRIVATE_CHAT_CREATED": await ProcessPrivateChatCreatedAsync(root); break;
                case "JOINED_CHAT": await ProcessJoinedChatAsync(root); break;
                case "LEFT_CHAT": await ProcessLeftChatAsync(root); break;
                case "CHAT_MARKED_AS_READ": await ProcessChatMarkedAsReadAsync(root); break;
                case "NEW_CHAT_MESSAGE_NOTIFICATION": await ProcessNewChatNotificationAsync(root); break;
                case "SEARCH_RESULTS":
                case "GLOBAL_SEARCH_RESULTS": await ProcessSearchResultsAsync(root); break;
                case "SEARCH_USERS_RESULTS": await ProcessSearchUsersResultsAsync(root); break;
                case "USER_ADDED_TO_CHAT":
                case "USER_ADDED": await ProcessUserAddedToChatAsync(root); break;
                case "MESSAGE_DELETED": await ProcessMessageDeletedAsync(root); break;
                case "DELETE_MESSAGE_RESPONSE": await ProcessDeleteMessageResponseAsync(root); break;
                case "CHAT_USERS": await ProcessChatUsersAsync(root); break;
                case "MESSAGE_RESTORED": await ProcessMessageRestoredAsync(root); break;
                case "MESSAGE_READ_CONFIRMATION": await ProcessMessageReadConfirmationAsync(root); break;
                case "MESSAGES_BATCH_READ": await ProcessMessagesBatchReadAsync(root); break;
                case "MESSAGE_UPDATED": await ProcessMessageUpdatedAsync(root); break;
                case "ACCOUNT_BANNED":
                    Dispatcher.Invoke(() =>
                    {
                        MessageBox.Show("Ваш аккаунт заблокирован администратором. Приложение будет закрыто.", "Блокировка", MessageBoxButton.OK, MessageBoxImage.Warning);
                        Application.Current.Shutdown();
                    });
                    break;
                default: Debug.WriteLine($"[ChatsPage] Необработанный тип: {type}"); break;
            }
        }
        #endregion

        // ============================================================================================================
        // ОБРАБОТЧИКИ ОТВЕТОВ СЕРВЕРА
        // ============================================================================================================
        #region Обработчики ответов сервера

        // ---------- Список чатов ----------
        private async Task ProcessChatListUpdateAsync(JsonElement root)
        {
            try
            {
                Debug.WriteLine("[ChatsPage] Обработка списка чатов");

                if (root.TryGetProperty("chats", out var chatsElement))
                {
                    var chatsJson = chatsElement.ToString();
                    Debug.WriteLine($"[ChatsPage] Получены чаты: {chatsJson}");

                    var chats = JsonSerializer.Deserialize<List<Chat>>(chatsJson, new JsonSerializerOptions
                    {
                        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                        PropertyNameCaseInsensitive = true
                    });

                    SafeInvoke(() =>
                    {
                        if (chats != null)
                        {
                            Debug.WriteLine($"[ChatsPage] Десериализовано {chats.Count} чатов");

                            var currentSelectedId = SelectedChat?.Id;

                            AvailableChats.Clear();
                            _displayedChatIds.Clear();

                            foreach (var chat in chats)
                            {
                                chat.UnreadCount = GetUnreadCountForChat(chat.Id);
                                AvailableChats.Add(chat);
                                _displayedChatIds.Add(chat.Id);
                                Debug.WriteLine($"[ChatsPage] Добавлен чат: {chat.Name} (ID: {chat.Id}, Unread: {chat.UnreadCount})");
                            }

                            if (currentSelectedId.HasValue)
                            {
                                var chatToSelect = AvailableChats.FirstOrDefault(c => c.Id == currentSelectedId.Value);
                                if (chatToSelect != null)
                                {
                                    SelectedChat = chatToSelect;
                                }
                            }

                            FilterChats();
                            Debug.WriteLine($"[ChatsPage] Список чатов обновлен. Всего: {AvailableChats.Count}");
                        }
                        else
                        {
                            Debug.WriteLine("[ChatsPage] Не удалось десериализовать чаты");
                        }
                    });
                }
                else
                {
                    Debug.WriteLine("[ChatsPage] В ответе нет свойства 'chats'");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка обновления списка чатов: {ex.Message}");
            }
        }

        // ---------- Выбор чата ----------
        private async Task ProcessChatSelectedAsync(JsonElement root)
        {
            try
            {
                var chatId = root.GetProperty("chatId").GetInt32();
                var chatName = root.GetProperty("chatName").GetString();
                var message = root.GetProperty("message").GetString();

                SafeInvoke(() =>
                {
                    Debug.WriteLine($"[ChatsPage] Чат выбран: {chatName}");
                    var chat = AvailableChats.FirstOrDefault(c => c.Id == chatId);
                    if (chat != null)
                    {
                        SelectedChat = chat;
                        _ = LoadChatParticipantsAsync(chatId);
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка выбора чата: {ex.Message}");
            }
        }

        // ---------- История сообщений ----------
        private async Task ProcessMessageHistoryUpdateAsync(JsonElement root)
        {
            try
            {
                Debug.WriteLine("[ChatsPage] Обработка истории сообщений");

                SafeInvoke(() => MessageHistory.Clear());

                if (root.TryGetProperty("messages", out var messagesElement))
                {
                    var messagesJson = messagesElement.ToString();
                    Debug.WriteLine($"[ChatsPage] Длина JSON истории: {messagesJson.Length}");

                    var newMessages = JsonSerializer.Deserialize<List<MessageUserInChat>>(
                        messagesJson,
                        new JsonSerializerOptions
                        {
                            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                            PropertyNameCaseInsensitive = true
                        });

                    if (newMessages != null)
                    {
                        Debug.WriteLine($"[ChatsPage] Десериализовано сообщений: {newMessages.Count}");

                        SafeInvoke(() =>
                        {
                            var sortedMessages = newMessages
                                .Where(m => m != null && m.Message != null && m.User != null)
                                .OrderBy(m => m.DateAndTime)
                                .ToList();

                            // Фильтрация удалённых сообщений: администратор видит все, обычные пользователи не видят удалённые
                            if (_currentUser.RoleId != 1)
                            {
                                sortedMessages = sortedMessages.Where(m => !m.IsDeleted).ToList();
                            }

                            foreach (var message in sortedMessages)
                            {
                                // Ссылка на исходное сообщение (цитата)
                                if (message.IdMessagesReferred.HasValue)
                                {
                                    var referred = sortedMessages.FirstOrDefault(m => m.IdMessage == message.IdMessagesReferred.Value);
                                    message.ReferredMessagePreview = referred?.Message?.Data != null
                                        ? (referred.Message.Data.Length > 50 ? referred.Message.Data[..50] + "…" : referred.Message.Data)
                                        : "сообщение удалено";
                                }

                                // Видимость кнопок для администратора
                                if (_currentUser.RoleId == 1)
                                {
                                    message.IsDeleteButtonVisible = !message.IsDeleted;
                                    message.IsRestoreButtonVisible = message.IsDeleted;
                                }
                                else
                                {
                                    message.IsDeleteButtonVisible = true;
                                    message.IsRestoreButtonVisible = false;
                                }

                                // Установка команды редактирования (только для своих сообщений)
                                if (message.User.Id == _currentUser.Id)
                                {
                                    message.EditCommand = new RelayCommand<int>(id => _ = EditMessageAsync(id));
                                }
                                // Установка прав на редактирование и удаление
                                message.CanEdit = !message.IsDeleted && message.User.Id == _currentUser.Id;
                                message.CanDelete = !message.IsDeleted && (message.User.Id == _currentUser.Id || _currentUser.RoleId == 1);

                                MessageHistory.Add(message);

                                // Обработка непрочитанных сообщений
                                if (message.User.Id != _currentUser.Id &&
                                    message.IsRead == false &&
                                    !IsMessageRead(message.IdMessage, message.IdChat))
                                {
                                    AddUnreadMessage(message.IdChat, message.IdMessage);
                                }

                                // Загрузка информации о файле, если есть
                                if (message.Message?.FileId != null)
                                    _ = LoadFileInfoAsync(message);
                            }

                            if (SelectedChat != null)
                            {
                                SelectedChat.UnreadCount = GetUnreadCountForChat(SelectedChat.Id);
                                NotifyPropertyChanged(nameof(AvailableChats));
                                FilterChats();
                            }

                            MessageScrollViewer.ScrollToEnd();
                            Debug.WriteLine($"[ChatsPage] Добавлено {MessageHistory.Count} сообщений в историю");
                        });
                    }
                    else
                    {
                        Debug.WriteLine("[ChatsPage] Нет сообщений для десериализации");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка загрузки истории: {ex.Message}");
            }
        }

        // ---------- Новое сообщение ----------
        private async Task ProcessNewMessageAsync(JsonElement root)
        {
            try
            {
                Debug.WriteLine("[ChatsPage] Обработка нового сообщения");

                if (!root.TryGetProperty("message", out var messageElement))
                {
                    Debug.WriteLine("[ChatsPage] В JSON нет свойства 'message'");
                    return;
                }

                var messageJson = messageElement.ToString();
                Debug.WriteLine($"[ChatsPage] JSON сообщения: {messageJson}");
                var newMessage = new MessageUserInChat();
                using var messageDoc = JsonDocument.Parse(messageJson);
                var messageRoot = messageDoc.RootElement;

                if (messageRoot.TryGetProperty("idMessage", out var idMessageElem))
                    newMessage.IdMessage = idMessageElem.GetInt32();

                if (messageRoot.TryGetProperty("idChat", out var idChatElem))
                    newMessage.IdChat = idChatElem.GetInt32();

                if (messageRoot.TryGetProperty("idUser", out var idUserElem))
                    newMessage.IdUser = idUserElem.GetInt32();

                // Чтение вложенного объекта message (текст и fileId)
                if (messageRoot.TryGetProperty("message", out var messageObjElem))
                {
                    newMessage.Message = new MessageObj();

                    if (messageObjElem.TryGetProperty("id", out var msgIdElem))
                        newMessage.Message.Id = msgIdElem.GetInt32();

                    if (messageObjElem.TryGetProperty("data", out var dataElem))
                        newMessage.Message.Data = dataElem.GetString();

                    if (messageObjElem.TryGetProperty("fileId", out var fileIdElem) && fileIdElem.ValueKind != JsonValueKind.Null)
                        newMessage.Message.FileId = fileIdElem.GetInt32();
                }

                // Поля верхнего уровня
                if (messageRoot.TryGetProperty("dateAndTime", out var dateElem))
                    newMessage.DateAndTime = dateElem.GetDateTime();
                if (messageRoot.TryGetProperty("isDeleted", out var isDeletedElem))
                    newMessage.IsDeleted = isDeletedElem.GetBoolean();
                if (messageRoot.TryGetProperty("isUpdate", out var isUpdateElem))
                    newMessage.IsUpdate = isUpdateElem.GetBoolean();
                if (messageRoot.TryGetProperty("isRead", out var isReadElem))
                    newMessage.IsRead = isReadElem.GetBoolean();
                if (messageRoot.TryGetProperty("idMessagesReferred", out var refElem) && refElem.ValueKind != JsonValueKind.Null)
                    newMessage.IdMessagesReferred = refElem.GetInt32();

                // Чтение пользователя
                if (messageRoot.TryGetProperty("user", out var userObjElem))
                {
                    newMessage.User = new UserObj();

                    if (userObjElem.TryGetProperty("id", out var userIdElem))
                        newMessage.User.Id = userIdElem.GetInt32();

                    if (userObjElem.TryGetProperty("login", out var loginElem))
                        newMessage.User.Login = loginElem.GetString();

                    if (userObjElem.TryGetProperty("name", out var nameElem))
                        newMessage.User.Name = nameElem.GetString();

                    if (userObjElem.TryGetProperty("surname", out var surnameElem))
                        newMessage.User.Surname = surnameElem.GetString();

                    if (userObjElem.TryGetProperty("secondSurname", out var secondSurnameElem))
                        newMessage.User.SecondSurname = secondSurnameElem.GetString();

                    if (userObjElem.TryGetProperty("avatarImageId", out var avatarElem))
                        newMessage.User.AvatarImageId = avatarElem.GetInt32();
                    
                }
                newMessage.CanEdit = !newMessage.IsDeleted && newMessage.User.Id == _currentUser.Id;
                newMessage.CanDelete = !newMessage.IsDeleted && (newMessage.User.Id == _currentUser.Id || _currentUser.RoleId == 1);

                if (newMessage.Message == null || newMessage.User == null)
                {
                    Debug.WriteLine("[ChatsPage] Не удалось получить все данные сообщения");
                    return;
                }

                // Превью цитаты
                if (newMessage.IdMessagesReferred.HasValue)
                {
                    var referred = MessageHistory.FirstOrDefault(m => m.IdMessage == newMessage.IdMessagesReferred.Value);
                    newMessage.ReferredMessagePreview = referred?.Message?.Data != null
                        ? (referred.Message.Data.Length > 50 ? referred.Message.Data[..50] + "…" : referred.Message.Data)
                        : "сообщение удалено";
                }

                // Видимость кнопок для администратора
                if (_currentUser.RoleId == 1)
                {
                    newMessage.IsDeleteButtonVisible = !newMessage.IsDeleted;
                    newMessage.IsRestoreButtonVisible = newMessage.IsDeleted;
                }
                else
                {
                    newMessage.IsDeleteButtonVisible = true;
                    newMessage.IsRestoreButtonVisible = false;
                }

                SafeInvoke(() =>
                {
                    bool isOwnMessage = newMessage.User.Id == _currentUser.Id;
                    bool isCurrentChat = SelectedChat != null && newMessage.IdChat == SelectedChat.Id;

                    Debug.WriteLine($"[ChatsPage] Новое сообщение: от {newMessage.User.Name}, мое: {isOwnMessage}, текущий чат: {isCurrentChat}");

                    if (isOwnMessage)
                    {
                        // Поиск временного сообщения (IdMessage == -1)
                        var existingTempMessage = MessageHistory.FirstOrDefault(m =>
                            m.IdMessage == -1 &&
                            Math.Abs((m.DateAndTime - newMessage.DateAndTime).TotalSeconds) < 2 &&
                            m.User?.Id == _currentUser.Id);

                        if (existingTempMessage != null)
                        {
                            newMessage.ReferredMessagePreview = existingTempMessage.ReferredMessagePreview
                                ?? newMessage.ReferredMessagePreview;
                            newMessage.EditCommand = new RelayCommand<int>(id => _ = EditMessageAsync(id));

                            var index = MessageHistory.IndexOf(existingTempMessage);
                            MessageHistory.RemoveAt(index);
                            MessageHistory.Insert(index, newMessage);
                            Debug.WriteLine($"[ChatsPage] Заменено временное сообщение на постоянное ID: {newMessage.IdMessage}");
                        }
                        else if (isCurrentChat)
                        {
                            newMessage.EditCommand = new RelayCommand<int>(id => _ = EditMessageAsync(id));
                            MessageHistory.Add(newMessage);
                            Debug.WriteLine($"[ChatsPage] Добавлено наше сообщение ID: {newMessage.IdMessage}");
                        }
                    }
                    else
                    {
                        if (isCurrentChat)
                        {
                            // Для чужих сообщений в текущем чате – добавляем команду редактирования (если это сообщение администратора, но обычно чужое)
                            // Команда редактирования нужна только для своих сообщений, но для единообразия можно установить
                            if (newMessage.User.Id == _currentUser.Id)
                                newMessage.EditCommand = new RelayCommand<int>(id => _ = EditMessageAsync(id));

                            MessageHistory.Add(newMessage);
                            Debug.WriteLine($"[ChatsPage] Добавлено чужое сообщение ID: {newMessage.IdMessage} в текущий чат");

                            _ = MarkMessageAsReadAsync(newMessage.IdMessage, newMessage.IdChat);

                            var chat = AvailableChats.FirstOrDefault(c => c.Id == newMessage.IdChat);
                            if (chat != null && chat.UnreadCount > 0)
                            {
                                chat.UnreadCount--;
                                NotifyPropertyChanged(nameof(AvailableChats));
                                FilterChats();
                            }
                        }
                        else
                        {
                            AddUnreadMessage(newMessage.IdChat, newMessage.IdMessage);
                            Debug.WriteLine($"[ChatsPage] Увеличено непрочитанное для чата {newMessage.IdChat}");

                            var chat = AvailableChats.FirstOrDefault(c => c.Id == newMessage.IdChat);
                            if (chat != null)
                            {
                                chat.UnreadCount = GetUnreadCountForChat(chat.Id);
                                NotifyPropertyChanged(nameof(AvailableChats));
                                FilterChats();
                            }
                        }
                    }

                    if (isCurrentChat)
                    {
                        MessageScrollViewer.ScrollToEnd();
                    }
                    if (newMessage.Message?.FileId != null)
                        _ = LoadFileInfoAsync(newMessage);
                });
                Debug.WriteLine($"[ChatsPage] Получено сообщение: текст='{newMessage.Message?.Data}', fileId={newMessage.Message?.FileId}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка обработки нового сообщения: {ex.Message}");
            }
        }

        // ---------- Удаление / восстановление ----------
        private async Task ProcessMessageDeletedAsync(JsonElement root)
        {
            try
            {
                var messageId = root.GetProperty("messageId").GetInt32();
                var chatId = root.GetProperty("chatId").GetInt32();

                SafeInvoke(() =>
                {
                    if (SelectedChat?.Id == chatId)
                    {
                        var message = MessageHistory.FirstOrDefault(m => m.IdMessage == messageId);
                        if (message != null)
                        {
                            if (_currentUser.RoleId != 1) // не админ
                            {
                                MessageHistory.Remove(message);
                            }
                            else
                            {
                                message.IsDeleted = true;
                                message.IsDeleteButtonVisible = false;
                                message.IsRestoreButtonVisible = true;
                                UpdateMessageHistoryDisplay(); // обновить привязки
                            }
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка обработки удаления: {ex.Message}");
            }
        }

        private async Task ProcessDeleteMessageResponseAsync(JsonElement root)
        {
            try
            {
                if (root.TryGetProperty("messageId", out var msgIdElement))
                {
                    var messageId = msgIdElement.GetInt32();
                    SafeInvoke(() =>
                    {
                        var message = MessageHistory.FirstOrDefault(m => m.IdMessage == messageId);
                        if (message != null)
                        {
                            if (_currentUser.RoleId == 1) // администратор
                            {
                                message.IsDeleted = true;
                                message.IsDeleteButtonVisible = false;
                                message.IsRestoreButtonVisible = true;
                                UpdateMessageHistoryDisplay();
                            }
                            else
                            {
                                MessageHistory.Remove(message);
                            }
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка обработки DELETE_MESSAGE_RESPONSE: {ex.Message}");
            }
        }

        private async Task RestoreMessageAsync(int messageId)
        {
            try
            {
                var request = new { type = "RESTORE_MESSAGE", messageId };
                var json = JsonSerializer.Serialize(request, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
                await GlobalMetods.SendJsonAsync(_ws, _cts, json);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка восстановления: {ex.Message}");
            }
        }

        private async Task ProcessMessageRestoredAsync(JsonElement root)
        {
            try
            {
                if (!root.TryGetProperty("message", out var msgElement))
                {
                    Debug.WriteLine("[ChatsPage] MESSAGE_RESTORED без свойства 'message'");
                    return;
                }

                var messageJson = msgElement.ToString();
                var restoredMessage = JsonSerializer.Deserialize<MessageUserInChat>(
                    messageJson,
                    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true });

                if (restoredMessage == null) return;

                SafeInvoke(() =>
                {
                    if (SelectedChat?.Id != restoredMessage.IdChat) return;

                    var existing = MessageHistory.FirstOrDefault(m => m.IdMessage == restoredMessage.IdMessage);
                    if (existing != null)
                    {
                        // Обновляем существующее сообщение (для администратора)
                        existing.IsDeleted = false;
                        existing.IsDeleteButtonVisible = true;
                        existing.IsRestoreButtonVisible = false;

                        // Если есть файл – загружаем информацию о нём
                        if (existing.Message?.FileId != null && existing.File == null)
                            _ = LoadFileInfoAsync(existing);
                    }
                    else
                    {
                        // Сообщения не было в истории – добавляем его в правильную позицию
                        restoredMessage.IsDeleteButtonVisible = true;
                        restoredMessage.IsRestoreButtonVisible = false;

                        // Добавляем превью цитаты, если есть
                        if (restoredMessage.IdMessagesReferred.HasValue)
                        {
                            var referred = MessageHistory.FirstOrDefault(m => m.IdMessage == restoredMessage.IdMessagesReferred.Value);
                            restoredMessage.ReferredMessagePreview = referred?.Message?.Data != null
                                ? (referred.Message.Data.Length > 50 ? referred.Message.Data[..50] + "…" : referred.Message.Data)
                                : "сообщение удалено";
                        }

                        // Вставляем в хронологическом порядке (по возрастанию DateAndTime)
                        int insertIndex = 0;
                        for (int i = 0; i < MessageHistory.Count; i++)
                        {
                            if (MessageHistory[i].DateAndTime > restoredMessage.DateAndTime)
                            {
                                insertIndex = i;
                                break;
                            }
                            insertIndex = i + 1;
                        }
                        MessageHistory.Insert(insertIndex, restoredMessage);

                        // Если есть файл – загружаем информацию о нём
                        if (restoredMessage.Message?.FileId != null && restoredMessage.File == null)
                            _ = LoadFileInfoAsync(restoredMessage);
                    }

                    UpdateMessageHistoryDisplay();
                    MessageScrollViewer.ScrollToEnd();
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка обработки MESSAGE_RESTORED: {ex.Message}");
            }
        }

        // ---------- Пересылка ----------
        private async Task ForwardMessageAsync(int messageId)
        {
            var message = MessageHistory.FirstOrDefault(m => m.IdMessage == messageId);
            if (message == null) return;

            var availableChats = AvailableChats.ToList();
            if (!availableChats.Any())
            {
                MessageBox.Show("Нет доступных чатов для пересылки.", "Пересылка", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dialog = new ForwardMessageDialog(availableChats);
            dialog.Owner = Window.GetWindow(this);
            if (dialog.ShowDialog() == true && dialog.SelectedChat != null)
            {
                var targetChat = dialog.SelectedChat;
                if (SelectedChat?.Id != targetChat.Id)
                {
                    SelectedChat = targetChat;
                    await Task.Delay(800);
                }

                string authorName = message.User != null ? $"{message.User.Name} {message.User.Surname}" : "Неизвестный пользователь";
                string prefix = $"↪ Переслано от {authorName}:\n";
                string newContent = prefix + (message.Message?.Data ?? "");
                int? fileId = message.Message?.FileId;
                await SendForwardedMessageAsync(targetChat.Id, newContent, fileId);
            }
        }

        private async Task SendForwardedMessageAsync(int chatId, string content, int? fileId)
        {
            var request = new
            {
                type = "TEXT_MESSAGE",
                content = content,
                chatId = chatId,
                fileId = fileId
            };
            var json = JsonSerializer.Serialize(request, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            await GlobalMetods.SendJsonAsync(_ws, _cts, json);
        }

        // ---------- Прочие обработчики (полные версии) ----------
        private async Task ProcessChatCreatedAndInvitedAsync(JsonElement root)
        {
            try
            {
                SafeInvoke(async () =>
                {
                    if (root.TryGetProperty("chat", out var chatElement))
                    {
                        var chatJson = chatElement.ToString();
                        var newChat = JsonSerializer.Deserialize<Chat>(chatJson, new JsonSerializerOptions
                        {
                            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                            PropertyNameCaseInsensitive = true
                        });

                        if (newChat != null)
                        {
                            await LoadAvailableChatsAsync();

                            var chat = AvailableChats.FirstOrDefault(c => c.Id == newChat.Id);
                            if (chat != null)
                            {
                                SelectedChat = chat;
                                await LoadMessageHistoryAsync();
                            }
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка обработки создания чата: {ex.Message}");
            }
        }

        private async Task ProcessChatCreatedWithUserAsync(JsonElement root)
        {
            try
            {
                SafeInvoke(async () =>
                {
                    if (root.TryGetProperty("chat", out var chatElement))
                    {
                        var chatJson = chatElement.ToString();
                        var newChat = JsonSerializer.Deserialize<Chat>(chatJson, new JsonSerializerOptions
                        {
                            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                            PropertyNameCaseInsensitive = true
                        });

                        if (newChat != null)
                        {
                            await LoadAvailableChatsAsync();

                            var chat = AvailableChats.FirstOrDefault(c => c.Id == newChat.Id);
                            if (chat != null)
                            {
                                SelectedChat = chat;
                                await LoadMessageHistoryAsync();
                            }
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка создания чата: {ex.Message}");
            }
        }

        private async Task ProcessChatCreatedAsync(JsonElement root)
        {
            try
            {
                if (root.TryGetProperty("chat", out var chatElement))
                {
                    var chatJson = chatElement.ToString();
                    var newChat = JsonSerializer.Deserialize<Chat>(chatJson, new JsonSerializerOptions
                    {
                        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                        PropertyNameCaseInsensitive = true
                    });

                    SafeInvoke(() =>
                    {
                        if (newChat != null && !_displayedChatIds.Contains(newChat.Id))
                        {
                            AvailableChats.Add(newChat);
                            _displayedChatIds.Add(newChat.Id);
                            FilterChats();
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка создания чата: {ex.Message}");
            }
        }

        private async Task ProcessPrivateChatCreatedAsync(JsonElement root)
        {
            try
            {
                if (root.TryGetProperty("chat", out var chatElement))
                {
                    var chatJson = chatElement.ToString();
                    var newChat = JsonSerializer.Deserialize<Chat>(chatJson, new JsonSerializerOptions
                    {
                        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                        PropertyNameCaseInsensitive = true
                    });

                    SafeInvoke(async () =>
                    {
                        if (newChat != null)
                        {
                            await LoadAvailableChatsAsync();
                            await Task.Delay(500);

                            var chat = AvailableChats.FirstOrDefault(c => c.Id == newChat.Id);
                            if (chat != null)
                            {
                                SelectedChat = chat;
                                await LoadMessageHistoryAsync();
                            }
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка приватного чата: {ex.Message}");
            }
        }

        private async Task ProcessJoinedChatAsync(JsonElement root)
        {
            try
            {
                var chatId = root.GetProperty("chatId").GetInt32();
                var message = root.GetProperty("message").GetString();

                await LoadAvailableChatsAsync();

                SafeInvoke(() =>
                {
                    DispatcherTimer timer = new DispatcherTimer();
                    timer.Interval = TimeSpan.FromMilliseconds(500);
                    int attempts = 0;
                    timer.Tick += async (sender, e) =>
                    {
                        attempts++;
                        try
                        {
                            var joinedChat = AvailableChats.FirstOrDefault(c => c.Id == chatId);
                            if (joinedChat != null)
                            {
                                timer.Stop();
                                IsGlobalSearchMode = false;
                                SelectedChat = joinedChat;
                                await Task.Delay(300);
                                await LoadMessageHistoryAsync();
                            }
                            else if (attempts >= 5)
                            {
                                timer.Stop();
                            }
                            else
                            {
                                await LoadAvailableChatsAsync();
                            }
                        }
                        catch (Exception ex)
                        {
                            timer.Stop();
                            Debug.WriteLine($"[ChatsPage] Ошибка: {ex.Message}");
                        }
                    };
                    timer.Start();
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка присоединения: {ex.Message}");
            }
        }

        private async Task ProcessLeftChatAsync(JsonElement root)
        {
            try
            {
                var chatId = root.GetProperty("chatId").GetInt32();
                var message = root.GetProperty("message").GetString();

                SafeInvoke(async () =>
                {
                    var chatToRemove = AvailableChats.FirstOrDefault(c => c.Id == chatId);
                    if (chatToRemove != null)
                    {
                        AvailableChats.Remove(chatToRemove);
                        _displayedChatIds.Remove(chatId);
                    }

                    if (SelectedChat != null && SelectedChat.Id == chatId)
                    {
                        SelectedChat = null;
                        MessageHistory.Clear();
                        NotifyPropertyChanged(nameof(ChatTitle));
                        NotifyPropertyChanged(nameof(IsChatSelected));
                    }

                    FilterChats();
                    await Task.Delay(100);
                    await LoadAvailableChatsAsync();
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка выхода: {ex.Message}");
            }
        }

        private async Task ProcessChatMarkedAsReadAsync(JsonElement root)
        {
            try
            {
                var chatId = root.GetProperty("chatId").GetInt32();

                SafeInvoke(() =>
                {
                    var chat = AvailableChats.FirstOrDefault(c => c.Id == chatId);
                    if (chat != null)
                    {
                        chat.UnreadCount = 0;
                        NotifyPropertyChanged(nameof(AvailableChats));
                        FilterChats();
                    }

                    MarkAllMessagesAsRead(chatId);

                    if (SelectedChat != null && SelectedChat.Id == chatId)
                    {
                        foreach (var message in MessageHistory)
                        {
                            if (message.Message != null)
                            {
                                message.IsRead = true;
                            }
                        }

                        var tempList = new ObservableCollection<MessageUserInChat>(MessageHistory);
                        MessageHistory.Clear();
                        foreach (var msg in tempList)
                        {
                            MessageHistory.Add(msg);
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка отметки чата: {ex.Message}");
            }
        }

        private async Task ProcessNewChatNotificationAsync(JsonElement root)
        {
            try
            {
                if (root.TryGetProperty("chatId", out var chatIdElement))
                {
                    var chatId = chatIdElement.GetInt32();
                    IncrementUnreadCount(chatId);

                    SafeInvoke(() =>
                    {
                        var chat = AvailableChats.FirstOrDefault(c => c.Id == chatId);
                        if (chat != null)
                        {
                            chat.UnreadCount = GetUnreadCountForChat(chatId);
                            NotifyPropertyChanged(nameof(AvailableChats));
                            FilterChats();
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка обработки уведомления: {ex.Message}");
            }
        }

        private async Task SearchUsersAsync()
        {
            if (string.IsNullOrWhiteSpace(UserSearchText) || SelectedChat == null) return;
            try
            {
                UserSearchStatus = "Поиск...";
                UserSearchResults.Clear();

                var request = new { type = "SEARCH_USERS", searchTerm = UserSearchText, threshold = 0.3 };
                var json = JsonSerializer.Serialize(request, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
                await GlobalMetods.SendJsonAsync(_ws, _cts, json);
            }
            catch (Exception ex) { Debug.WriteLine($"[ChatsPage] Ошибка поиска: {ex.Message}"); UserSearchStatus = "Ошибка поиска"; }
        }

        private async Task AddUserToChatAsync(int userId)
        {
            if (SelectedChat == null || userId <= 0) return;
            try
            {
                UserSearchStatus = "Добавление...";
                var request = new { type = "ADD_USER_TO_CHAT", chatId = SelectedChat.Id, userId };
                var json = JsonSerializer.Serialize(request, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
                await GlobalMetods.SendJsonAsync(_ws, _cts, json);
            }
            catch (Exception ex) { Debug.WriteLine($"[ChatsPage] Ошибка добавления: {ex.Message}"); UserSearchStatus = "Ошибка добавления"; }
        }

        private async Task ProcessSearchResultsAsync(JsonElement root)
        {
            try
            {
                Debug.WriteLine("[ChatsPage] Обработка результатов поиска");

                SafeInvoke(() => SearchResults.Clear());

                if (root.TryGetProperty("results", out var resultsElement))
                {
                    var resultsJson = resultsElement.ToString();
                    Debug.WriteLine($"[ChatsPage] JSON результатов: {resultsJson}");

                    try
                    {
                        using var doc = JsonDocument.Parse(resultsJson);
                        var resultsArray = doc.RootElement.EnumerateArray();

                        SafeInvoke(() =>
                        {
                            bool hasResults = false;

                            foreach (var resultElement in resultsArray)
                            {
                                try
                                {
                                    var searchResult = new SearchResult();

                                    if (resultElement.TryGetProperty("type", out var typeElement))
                                        searchResult.Type = typeElement.GetString();

                                    if (resultElement.TryGetProperty("id", out var idElement))
                                        searchResult.Id = idElement.GetInt32();

                                    // Временно читаем name (может быть перезаписано для пользователя)
                                    if (resultElement.TryGetProperty("name", out var nameElement))
                                        searchResult.Name = nameElement.GetString();

                                    if (resultElement.TryGetProperty("chatType", out var chatTypeElement))
                                    {
                                        if (chatTypeElement.ValueKind == JsonValueKind.String)
                                        {
                                            searchResult.ChatType = chatTypeElement.GetString();
                                        }
                                        else if (chatTypeElement.ValueKind == JsonValueKind.Object)
                                        {
                                            if (chatTypeElement.TryGetProperty("name", out var chatTypeName))
                                                searchResult.ChatType = chatTypeName.GetString();
                                        }
                                    }

                                    if (resultElement.TryGetProperty("description", out var descElement))
                                        searchResult.Description = descElement.GetString();

                                    if (resultElement.TryGetProperty("isJoined", out var joinedElement))
                                        searchResult.IsJoined = joinedElement.GetBoolean();

                                    if (resultElement.TryGetProperty("similarity", out var similarityElement))
                                        searchResult.Similarity = similarityElement.GetDouble();

                                    if (resultElement.TryGetProperty("memberCount", out var memberCountElement))
                                        searchResult.MemberCount = memberCountElement.GetInt32();

                                    // ========== ОБРАБОТКА ПОЛЬЗОВАТЕЛЯ ==========
                                    if (searchResult.Type == "user")
                                    {
                                        // Извлекаем логин
                                        if (resultElement.TryGetProperty("login", out var loginElem))
                                            searchResult.Description = loginElem.GetString();

                                        // Извлекаем имя и фамилию отдельно
                                        string firstName = "", lastName = "";
                                        if (resultElement.TryGetProperty("name", out var firstNameElem))
                                            firstName = firstNameElem.GetString();
                                        if (resultElement.TryGetProperty("surname", out var lastNameElem))
                                            lastName = lastNameElem.GetString();

                                        // Формируем полное имя для отображения
                                        searchResult.Name = $"{firstName} {lastName}".Trim();

                                        // Создаём объект пользователя
                                        searchResult.User = new UserObj
                                        {
                                            Id = searchResult.Id,
                                            Name = firstName,
                                            Surname = lastName,
                                            Login = searchResult.Description
                                        };
                                    }
                                    else
                                    {
                                        // Для остальных типов (чаты) пробуем прочитать вложенного пользователя
                                        if (resultElement.TryGetProperty("user", out var userElement))
                                        {
                                            try
                                            {
                                                var userJson = userElement.ToString();
                                                searchResult.User = JsonSerializer.Deserialize<UserObj>(userJson, new JsonSerializerOptions
                                                {
                                                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                                                    PropertyNameCaseInsensitive = true
                                                });
                                            }
                                            catch { }
                                        }
                                    }
                                    // =============================================

                                    SearchResults.Add(searchResult);
                                    hasResults = true;
                                    Debug.WriteLine($"[ChatsPage] Добавлен результат: {searchResult.Type} - {searchResult.Name}");
                                }
                                catch (Exception ex)
                                {
                                    Debug.WriteLine($"[ChatsPage] Ошибка обработки элемента: {ex.Message}");
                                }
                            }

                            if (!hasResults)
                            {
                                SearchResults.Add(new SearchResult
                                {
                                    Type = "info",
                                    Name = "Ничего не найдено",
                                    Description = "Попробуйте изменить запрос поиска",
                                    Similarity = 0
                                });
                            }

                            NotifyPropertyChanged(nameof(SearchResults));
                            Debug.WriteLine($"[ChatsPage] Результатов поиска: {SearchResults.Count}");
                        });
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"[ChatsPage] Ошибка парсинга JSON: {ex.Message}");

                        SafeInvoke(() =>
                        {
                            SearchResults.Add(new SearchResult
                            {
                                Type = "info",
                                Name = "Ошибка данных",
                                Description = "Не удалось обработать результаты",
                                Similarity = 0
                            });
                        });
                    }
                }
                else
                {
                    Debug.WriteLine("[ChatsPage] В ответе нет свойства 'results'");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка обработки результатов поиска: {ex.Message}");
            }
        }

        private async Task ProcessSearchUsersResultsAsync(JsonElement root)
        {
            try
            {
                SafeInvoke(() => UserSearchResults.Clear());

                if (root.TryGetProperty("results", out var resultsElement))
                {
                    var resultsJson = resultsElement.ToString();
                    Debug.WriteLine($"[ChatsPage] Результаты поиска пользователей: {resultsJson}");

                    using var doc = JsonDocument.Parse(resultsJson);
                    var resultsArray = doc.RootElement.EnumerateArray();

                    SafeInvoke(() =>
                    {
                        int count = 0;
                        foreach (var resultElement in resultsArray)
                        {
                            var searchResult = new SearchResult { Type = "user" };

                            if (resultElement.TryGetProperty("id", out var idElem))
                                searchResult.Id = idElem.GetInt32();

                            // Имя + Фамилия
                            string name = "";
                            if (resultElement.TryGetProperty("name", out var nameElem))
                                name = nameElem.GetString();
                            if (resultElement.TryGetProperty("surname", out var surnameElem))
                                name += " " + surnameElem.GetString();
                            searchResult.Name = name.Trim();

                            // Логин как описание
                            if (resultElement.TryGetProperty("login", out var loginElem))
                                searchResult.Description = loginElem.GetString();

                            if (resultElement.TryGetProperty("similarity", out var simElem))
                                searchResult.Similarity = simElem.GetDouble();

                            UserSearchResults.Add(searchResult);
                            count++;
                        }

                        UserSearchStatus = count == 0 ? "Ничего не найдено" : $"Найдено пользователей: {count}";
                        Debug.WriteLine($"[ChatsPage] Добавлено результатов поиска пользователей: {count}");
                    });
                }
                else
                {
                    SafeInvoke(() => UserSearchStatus = "Нет результатов");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка обработки результатов поиска пользователей: {ex.Message}");
                SafeInvoke(() => UserSearchStatus = "Ошибка обработки");
            }
        }

        private async Task ProcessUserAddedToChatAsync(JsonElement root)
        {
            try
            {
                var userId = root.GetProperty("userId").GetInt32();
                var chatId = root.GetProperty("chatId").GetInt32();
                var userName = root.TryGetProperty("userName", out var nameElem) ? nameElem.GetString() : "Пользователь";

                SafeInvoke(() =>
                {
                    UserSearchStatus = $"{userName} добавлен в чат";
                    var toRemove = UserSearchResults.FirstOrDefault(r => r.Id == userId);
                    if (toRemove != null)
                        UserSearchResults.Remove(toRemove);

                    // Обновить список участников чата
                    _ = LoadChatParticipantsAsync(chatId);
                });

                await Task.Delay(3000);
                SafeInvoke(() =>
                {
                    if (UserSearchStatus == $"{userName} добавлен в чат")
                        UserSearchStatus = "";
                    // Закрыть панель поиска и показать список участников
                    IsAddingUser = false;
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка подтверждения добавления: {ex.Message}");
                SafeInvoke(() => UserSearchStatus = "Ошибка подтверждения");
            }
        }

        private async Task ProcessMessageReadConfirmationAsync(JsonElement root)
        {
            try
            {
                Debug.WriteLine("[ChatsPage] Обработка подтверждения прочтения");

                var messageId = root.GetProperty("messageId").GetInt32();
                var chatId = root.GetProperty("chatId").GetInt32();
                var readByUserName = root.GetProperty("readByUserName").GetString();
                var readByUserLogin = root.GetProperty("readByUserLogin").GetString();

                SafeInvoke(() =>
                {
                    Debug.WriteLine($"[ChatsPage] {readByUserName} прочитал ваше сообщение #{messageId} в чате {chatId}");

                    if (SelectedChat != null && SelectedChat.Id == chatId)
                    {
                        var ourMessage = MessageHistory.FirstOrDefault(m =>
                            m.IdMessage == messageId &&
                            m.User?.Id == _currentUser.Id);

                        if (ourMessage != null && ourMessage.Message != null && !ourMessage.IsRead)
                        {
                            ourMessage.IsRead = true;
                            UpdateMessageHistoryDisplay();
                            Debug.WriteLine($"[ChatsPage] Статус сообщения {messageId} обновлен: прочитано {readByUserName}");
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка обработки подтверждения прочтения: {ex.Message}");
            }
        }

        private async Task ProcessMessagesBatchReadAsync(JsonElement root)
        {
            try
            {
                Debug.WriteLine("[ChatsPage] Обработка массового прочтения сообщений");

                var chatId = root.GetProperty("chatId").GetInt32();
                var readByUserId = root.GetProperty("readByUserId").GetInt32();
                var readByUserName = root.GetProperty("readByUserName").GetString();
                var messageIds = root.GetProperty("messageIds").EnumerateArray()
                    .Select(x => x.GetInt32())
                    .ToList();

                SafeInvoke(() =>
                {
                    Debug.WriteLine($"[ChatsPage] {readByUserName} прочитал {messageIds.Count} сообщений в чате {chatId}");

                    if (SelectedChat != null && SelectedChat.Id == chatId)
                    {
                        bool updated = false;
                        foreach (var messageId in messageIds)
                        {
                            var message = MessageHistory.FirstOrDefault(m =>
                                m.IdMessage == messageId &&
                                m.User?.Id == _currentUser.Id);

                            if (message != null && message.Message != null && !message.IsRead)
                            {
                                message.IsRead = true;
                                updated = true;
                                Debug.WriteLine($"[ChatsPage] Статус нашего сообщения {messageId} обновлен на 'прочитано'");
                            }
                        }

                        if (updated)
                        {
                            UpdateMessageHistoryDisplay();
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка обработки массового прочтения: {ex.Message}");
            }
        }

        // ---------- Участники чата ----------
        private async Task LoadChatParticipantsAsync(int chatId)
        {
            try
            {
                var request = new { type = "GET_CHAT_USERS", chatId };
                var json = JsonSerializer.Serialize(request, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
                await GlobalMetods.SendJsonAsync(_ws, _cts, json);
            }
            catch (Exception ex) { Debug.WriteLine($"[ChatsPage] Ошибка запроса участников: {ex.Message}"); }
        }

        private async Task ProcessChatUsersAsync(JsonElement root)
        {
            try
            {
                SafeInvoke(() => ChatParticipants.Clear());
                if (root.TryGetProperty("users", out var usersArray))
                {
                    SafeInvoke(() =>
                    {
                        foreach (var user in usersArray.EnumerateArray())
                        {
                            int userId = user.GetProperty("userId").GetInt32();
                            string fullName = $"{user.GetProperty("name").GetString()} {user.GetProperty("surname").GetString()}";
                            int? avatarId = null;
                            if (user.TryGetProperty("avatarImageId", out var av) && av.ValueKind != JsonValueKind.Null)
                                avatarId = av.GetInt32();

                            ChatParticipants.Add(new ChatParticipantViewModel
                            {
                                UserId = userId,
                                FullName = fullName,
                                AvatarImageId = avatarId
                            });
                        }
                    });
                }
            }
            catch (Exception ex) { Debug.WriteLine($"[ChatsPage] Ошибка обработки участников: {ex.Message}"); }
        }
        #endregion

        // ============================================================================================================
        // РАБОТА С СООБЩЕНИЯМИ (ОТПРАВКА, ИСТОРИЯ, ПРОЧТЕНИЕ)
        // ============================================================================================================
        #region Отправка и история
        private async Task ProcessMessageUpdatedAsync(JsonElement root)
        {
            try
            {
                if (!root.TryGetProperty("message", out var msgElement))
                {
                    Debug.WriteLine("[ChatsPage] MESSAGE_UPDATED без свойства 'message'");
                    return;
                }

                var messageJson = msgElement.ToString();
                var updatedMessage = JsonSerializer.Deserialize<MessageUserInChat>(
                    messageJson,
                    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true });

                if (updatedMessage == null) return;

                SafeInvoke(() =>
                {
                    if (SelectedChat?.Id != updatedMessage.IdChat) return;

                    var existing = MessageHistory.FirstOrDefault(m => m.IdMessage == updatedMessage.IdMessage);
                    if (existing != null)
                    {
                        // Обновляем текст и флаг IsUpdate
                        existing.Message.Data = updatedMessage.Message.Data;
                        existing.IsUpdate = updatedMessage.IsUpdate;
                        existing.DateAndTime = updatedMessage.DateAndTime; // возможно, дата не меняется
                                                                           // Если нужно обновить файл и т.д.
                        UpdateMessageHistoryDisplay();
                        MessageScrollViewer.ScrollToEnd();
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка обработки MESSAGE_UPDATED: {ex.Message}");
            }
        }

        private async Task EditMessageAsync(int messageId)
        {
            var message = MessageHistory.FirstOrDefault(m => m.IdMessage == messageId);
            if (message == null || message.User.Id != _currentUser.Id) return;

            message.IsEditing = true;
            message.EditText = message.Message.Data;
            // Эти изменения автоматически уведомят UI через PropertyChanged
        }

        private async Task SaveEditedMessageAsync(int messageId)
        {
            var message = MessageHistory.FirstOrDefault(m => m.IdMessage == messageId);
            if (message == null || !message.IsEditing) return;

            string newText = message.EditText?.Trim();
            if (string.IsNullOrEmpty(newText) || newText == message.Message.Data)
            {
                message.IsEditing = false;
                return;
            }

            // Отправляем запрос на сервер
            var request = new
            {
                type = "EDIT_MESSAGE",
                messageId = messageId,
                chatId = message.IdChat,
                newContent = newText
            };
            var json = JsonSerializer.Serialize(request, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            await GlobalMetods.SendJsonAsync(_ws, _cts, json);

            // Временно показываем новое сообщение в UI (будет заменено после ответа сервера)
            message.Message.Data = newText;
            message.IsUpdate = true;
            message.IsEditing = false;
        }

        private void CancelEditMessage(int messageId)
        {
            var message = MessageHistory.FirstOrDefault(m => m.IdMessage == messageId);
            if (message != null)
                message.IsEditing = false;
        }

        private async Task SendMessageAsync()
        {
            if (SelectedChat == null) return;

            // Если нет текста и нет ожидающего файла – не отправляем
            if (string.IsNullOrWhiteSpace(CurrentMessage) && PendingFile == null)
                return;

            try
            {
                string messageToSend = CurrentMessage?.Trim() ?? "";
                int? referredId = ReplyingToMessage?.IdMessage;
                int? fileIdToSend = null;

                // Если есть ожидающий файл – загружаем его на сервер
                if (PendingFile != null && !string.IsNullOrEmpty(_pendingFilePath))
                {
                    Mouse.OverrideCursor = Cursors.Wait;
                    try
                    {
                        var uploadedId = await UploadFileAsync(_pendingFilePath);
                        if (uploadedId.HasValue)
                            fileIdToSend = uploadedId.Value;
                        else
                        {
                            MessageBox.Show("Не удалось загрузить файл", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                            return;
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Ошибка загрузки файла: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }
                    finally
                    {
                        Mouse.OverrideCursor = null;
                        PendingFile = null;
                        _pendingFilePath = null;
                    }
                }

                // Создаём временное сообщение для мгновенного отображения в UI
                var tempMessage = new MessageUserInChat
                {
                    IdChat = SelectedChat.Id,
                    IdUser = _currentUser.Id,
                    IdMessage = -1, // временный ID
                    DateAndTime = DateTime.Now,
                    IsRead = false,
                    Message = new MessageObj
                    {
                        Id = -1,
                        Data = messageToSend,
                        FileId = fileIdToSend
                    },
                    User = new UserObj
                    {
                        Id = _currentUser.Id,
                        Name = _currentUser.Name,
                        Surname = _currentUser.Surname,
                        AvatarImageId = _currentUser.AvatarImageId
                    },
                    IdMessagesReferred = referredId,
                    ReferredMessagePreview = ReplyingToMessage?.Message?.Data != null
                        ? (ReplyingToMessage.Message.Data.Length > 50
                            ? ReplyingToMessage.Message.Data.Substring(0, 50) + "…"
                            : ReplyingToMessage.Message.Data)
                        : null
                };

                // Если есть файл – добавим его во временное сообщение, чтобы кнопка скачивания отображалась сразу
                if (fileIdToSend.HasValue && !string.IsNullOrEmpty(_pendingFilePath))
                {
                    tempMessage.File = new FileAttachment
                    {
                        FileId = fileIdToSend.Value,
                        FileName = Path.GetFileName(_pendingFilePath),
                        FileSize = new FileInfo(_pendingFilePath).Length,
                        LocalFilePath = _pendingFilePath // для предпросмотра изображения
                    };
                }

                SafeInvoke(() =>
                {
                    MessageHistory.Add(tempMessage);
                    CurrentMessage = "";
                    MessageScrollViewer.ScrollToEnd();
                });

                // Формируем запрос на сервер
                var request = new
                {
                    type = "TEXT_MESSAGE",
                    content = messageToSend,
                    chatId = SelectedChat.Id,
                    idMessagesReferred = referredId,
                    fileId = fileIdToSend
                };

                // Сбрасываем ответ после отправки
                ReplyingToMessage = null;

                var requestJson = JsonSerializer.Serialize(request, new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                });

                await GlobalMetods.SendJsonAsync(_ws, _cts, requestJson);
                Debug.WriteLine($"[ChatsPage] Сообщение отправлено на сервер: {messageToSend}, fileId={fileIdToSend}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка отправки сообщения: {ex.Message}");
                // В случае ошибки можно удалить временное сообщение
                SafeInvoke(() =>
                {
                    var lastTemp = MessageHistory.LastOrDefault(m => m.IdMessage == -1 && m.IdUser == _currentUser.Id);
                    if (lastTemp != null)
                        MessageHistory.Remove(lastTemp);
                });
                MessageBox.Show("Не удалось отправить сообщение", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                CurrentMessage = "";
            }
        }

        private async Task DeleteMessageAsync(int messageId)
        {
            try
            {
                var request = new { type = "DELETE_MESSAGE", messageId = messageId };
                var json = JsonSerializer.Serialize(request, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
                await GlobalMetods.SendJsonAsync(_ws, _cts, json);
                Debug.WriteLine($"[ChatsPage] Запрошено удаление сообщения {messageId}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка удаления сообщения: {ex.Message}");
                MessageBox.Show("Не удалось удалить сообщение: " + ex.Message);
            }
        }

        private async Task MarkMessageAsReadAsync(int messageId, int chatId)
        {
            try
            {
                var request = new
                {
                    type = "MARK_AS_READ",
                    messageId = messageId
                };

                var requestJson = JsonSerializer.Serialize(request, new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                });

                await GlobalMetods.SendJsonAsync(_ws, _cts, requestJson);
                Debug.WriteLine($"[ChatsPage] Отправлено подтверждение прочтения сообщения {messageId}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка отправки подтверждения прочтения: {ex.Message}");
            }
        }

        private async Task LoadAvailableChatsAsync()
        {
            try
            {
                Debug.WriteLine("[ChatsPage] Запрашиваем список чатов...");

                var request = new
                {
                    type = "GET_CHATS"
                };

                var requestJson = JsonSerializer.Serialize(request, new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                });

                Debug.WriteLine($"[ChatsPage] Отправляем запрос: {requestJson}");
                await GlobalMetods.SendJsonAsync(_ws, _cts, requestJson);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка загрузки чатов: {ex.Message}");
            }
        }

        private async Task SelectChatAsync(int chatId)
        {
            try
            {
                _isSelectingChat = true;

                SafeInvoke(() =>
                {
                    MessageHistory.Clear();
                });

                _chatLastSeen[chatId] = DateTime.Now;

                var request = new
                {
                    type = "SELECT_CHAT",
                    chatId = chatId
                };

                var requestJson = JsonSerializer.Serialize(request, new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                });

                await GlobalMetods.SendJsonAsync(_ws, _cts, requestJson);

                await Task.Delay(300);
                await LoadMessageHistoryAsync();

                await MarkChatAsReadAsync(chatId);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка выбора чата: {ex.Message}");
            }
            finally
            {
                _isSelectingChat = false;
            }
        }

        private async Task LoadMessageHistoryAsync()
        {
            if (SelectedChat == null) return;

            try
            {
                Debug.WriteLine($"[ChatsPage] Запрашиваем историю для чата {SelectedChat.Id}");

                var request = new
                {
                    type = "GET_HISTORY"
                };

                var requestJson = JsonSerializer.Serialize(request, new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                });

                await GlobalMetods.SendJsonAsync(_ws, _cts, requestJson);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка загрузки истории: {ex.Message}");
            }
        }

        private async Task MarkChatAsReadAsync(int chatId)
        {
            try
            {
                var chatRequest = new
                {
                    type = "MARK_CHAT_AS_READ",
                    chatId = chatId
                };

                var chatRequestJson = JsonSerializer.Serialize(chatRequest);
                await GlobalMetods.SendJsonAsync(_ws, _cts, chatRequestJson);
                Debug.WriteLine($"[ChatsPage] Отправлен запрос на отметку чата {chatId} как прочитанного");

                SafeInvoke(() =>
                {
                    MarkAllMessagesAsRead(chatId);

                    var chat = AvailableChats.FirstOrDefault(c => c.Id == chatId);
                    if (chat != null)
                    {
                        chat.UnreadCount = 0;
                        NotifyPropertyChanged(nameof(AvailableChats));
                        FilterChats();
                    }

                    if (SelectedChat != null && SelectedChat.Id == chatId)
                    {
                        foreach (var message in MessageHistory)
                        {
                            if (message.Message != null && message.User?.Id != _currentUser.Id)
                            {
                                message.IsRead = true;
                            }
                        }
                        UpdateMessageHistoryDisplay();
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка отметки чата: {ex.Message}");
            }
        }
        #endregion

        // ============================================================================================================
        // УПРАВЛЕНИЕ НЕПРОЧИТАННЫМИ
        // ============================================================================================================
        #region Управление непрочитанными
        private void AddUnreadMessage(int chatId, int messageId)
        {
            if (!_unreadCounts.ContainsKey(chatId))
            {
                _unreadCounts[chatId] = 0;
            }

            if (!IsMessageRead(messageId, chatId))
            {
                _unreadCounts[chatId]++;

                if (!_readMessageIds.ContainsKey(chatId))
                {
                    _readMessageIds[chatId] = new List<int>();
                }
            }
        }

        private void IncrementUnreadCount(int chatId)
        {
            if (!_unreadCounts.ContainsKey(chatId))
            {
                _unreadCounts[chatId] = 0;
            }
            _unreadCounts[chatId]++;
        }

        private void MarkMessageAsRead(int chatId, int messageId)
        {
            if (_unreadCounts.ContainsKey(chatId) && _unreadCounts[chatId] > 0)
            {
                _unreadCounts[chatId]--;

                if (!_readMessageIds.ContainsKey(chatId))
                {
                    _readMessageIds[chatId] = new List<int>();
                }

                if (!_readMessageIds[chatId].Contains(messageId))
                {
                    _readMessageIds[chatId].Add(messageId);
                }
            }
        }

        private void MarkAllMessagesAsRead(int chatId)
        {
            if (_unreadCounts.ContainsKey(chatId))
            {
                _unreadCounts[chatId] = 0;
            }

            if (!_readMessageIds.ContainsKey(chatId))
            {
                _readMessageIds[chatId] = new List<int>();
            }

            _chatLastSeen[chatId] = DateTime.Now;
        }

        private int GetUnreadCountForChat(int chatId)
        {
            return _unreadCounts.TryGetValue(chatId, out var count) ? count : 0;
        }

        private bool IsMessageRead(int messageId, int chatId)
        {
            return _readMessageIds.TryGetValue(chatId, out var readMessages) &&
                   readMessages.Contains(messageId);
        }
        #endregion

        // ============================================================================================================
        // ВСПОМОГАТЕЛЬНЫЕ МЕТОДЫ UI
        // ============================================================================================================
        #region Вспомогательные UI
        private void SafeInvoke(Action action)
        {
            try
            {
                if (Application.Current?.Dispatcher == null)
                    return;

                if (Application.Current.Dispatcher.CheckAccess())
                {
                    action();
                }
                else
                {
                    Application.Current.Dispatcher.Invoke(action);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"SafeInvoke error: {ex.Message}");
            }
        }

        private void UpdateMessageHistoryDisplay()
        {
            try
            {
                var tempList = new ObservableCollection<MessageUserInChat>(MessageHistory);
                MessageHistory.Clear();
                foreach (var msg in tempList)
                {
                    MessageHistory.Add(msg);
                }
                Debug.WriteLine("[ChatsPage] Отображение истории сообщений обновлено");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка обновления отображения: {ex.Message}");
            }
        }

        private void ToggleActions(MessageUserInChat msg)
        {
            if (msg == null) return;

            // Закрываем панели у всех остальных сообщений
            foreach (var m in MessageHistory)
            {
                if (m != msg && m.IsActionsVisible)
                    m.IsActionsVisible = false;
            }
            // Переключаем состояние выбранного
            msg.IsActionsVisible = !msg.IsActionsVisible;

            // Принудительно обновляем UI, чтобы изменения вступили в силу
            RefreshMessagesDisplay();
        }

        private void HideActions(MessageUserInChat msg)
        {
            if (msg != null && msg.IsActionsVisible)
            {
                msg.IsActionsVisible = false;
                RefreshMessagesDisplay();
            }
        }

        private void RefreshMessagesDisplay()
        {
            SafeInvoke(() =>
            {
                var scrollViewer = MessageScrollViewer;
                bool isAtBottom = false;
                if (scrollViewer != null)
                {
                    isAtBottom = Math.Abs(scrollViewer.VerticalOffset - scrollViewer.ScrollableHeight) < 1;
                }

                UpdateMessageHistoryDisplay();

                if (scrollViewer != null && isAtBottom)
                {
                    scrollViewer.ScrollToEnd();
                }
            });
        }

        private void FilterChats()
        {
            SafeInvoke(() =>
            {
                FilteredChats.Clear();

                if (AvailableChats == null || !AvailableChats.Any())
                    return;

                IEnumerable<Chat> chatsToShow = _isGlobalSearchMode ?
                    AvailableChats :
                    AvailableChats.Where(c => c.IsJoined == true);

                if (string.IsNullOrWhiteSpace(SearchText))
                {
                    foreach (var chat in chatsToShow)
                    {
                        FilteredChats.Add(chat);
                    }
                }
                else
                {
                    var searchLower = SearchText.ToLower();
                    foreach (var chat in chatsToShow.Where(c =>
                        c.Name.ToLower().Contains(searchLower) ||
                        (c.ChatType?.Name?.ToLower()?.Contains(searchLower) ?? false)))
                    {
                        FilteredChats.Add(chat);
                    }
                }

                if (!FilteredChats.Any() && SelectedChat != null)
                {
                    SelectedChat = null;
                    MessageHistory.Clear();
                    NotifyPropertyChanged(nameof(ChatTitle));
                    NotifyPropertyChanged(nameof(IsChatSelected));
                }
            });
        }

        private void ClearSearchResults()
        {
            SafeInvoke(() => SearchResults.Clear());
        }

        private async Task GlobalSearchAsync()
        {
            if (string.IsNullOrWhiteSpace(SearchText)) return;

            try
            {
                Debug.WriteLine($"[ChatsPage] Выполняю глобальный поиск: '{SearchText}'");

                var request = new
                {
                    type = "GLOBAL_SEARCH",
                    searchTerm = SearchText,
                    threshold = 0.2,
                    maxResults = 50
                };

                var requestJson = JsonSerializer.Serialize(request, new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                });

                Debug.WriteLine($"[ChatsPage] Отправляю запрос: {requestJson}");

                await GlobalMetods.SendJsonAsync(_ws, _cts, requestJson);

                SafeInvoke(() =>
                {
                    SearchResults.Clear();
                    SearchResults.Add(new SearchResult
                    {
                        Type = "info",
                        Name = "Поиск...",
                        Description = "Выполняется поиск, пожалуйста подождите",
                        Similarity = 0
                    });
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка поиска: {ex.Message}");
            }
        }

        private async Task ExecuteSearchAsync()
        {
            if (string.IsNullOrWhiteSpace(SearchText)) return;

            if (_isGlobalSearchMode)
            {
                await GlobalSearchAsync();
            }
            else
            {
                FilterChats();
            }
        }

        private void ProcessUIActions()
        {
        }

        private async Task ForceRefreshChatsAsync()
        {
            SafeInvoke(() =>
            {
                AvailableChats.Clear();
                _displayedChatIds.Clear();
                FilteredChats.Clear();
            });

            await LoadAvailableChatsAsync();
            await Task.Delay(1000);
        }

        private async void RefreshChatsButton_Click(object sender, RoutedEventArgs e)
        {
            await ForceRefreshChatsAsync();
        }

        private void HandleSearchResultSelection(SearchResult searchResult)
        {
            Debug.WriteLine($"[ChatsPage] Выбран результат: {searchResult.Type} - {searchResult.Name}");

            if (searchResult.Type == "chat")
            {
                var existingChat = AvailableChats.FirstOrDefault(c => c.Id == searchResult.Id);

                if (existingChat != null && existingChat.IsJoined.GetValueOrDefault())
                {
                    SelectedChat = existingChat;
                    IsGlobalSearchMode = false;
                    SearchText = "";
                    _ = LoadMessageHistoryAsync();
                    Debug.WriteLine($"[ChatsPage] Выбран существующий чат: {existingChat.Name}");
                }
                else
                {
                    _ = JoinChatAndSwitchAsync(searchResult);
                }
            }
            else if (searchResult.Type == "user" && searchResult.User != null)
            {
                Debug.WriteLine($"[ChatsPage] Создание чата с пользователем: {searchResult.User.Name}");
                _ = ShowCreateChatDialogAsync(searchResult.User);
            }
            else if (searchResult.Type == "info")
            {
                Debug.WriteLine($"[ChatsPage] Информационный результат: {searchResult.Name}");
            }
        }

        private async Task JoinChatAndSwitchAsync(SearchResult searchResult)
        {
            Mouse.OverrideCursor = Cursors.Wait;
            try
            {
                Debug.WriteLine($"[ChatsPage] Присоединяюсь к чату: {searchResult.Id}");

                await JoinChatAsync(searchResult.Id);

                await Task.Delay(1000);
                await ForceRefreshChatsAsync();

                var joinedChat = AvailableChats.FirstOrDefault(c => c.Id == searchResult.Id);
                if (joinedChat != null)
                {
                    IsGlobalSearchMode = false;
                    SearchText = "";
                    SelectedChat = joinedChat;
                    await LoadMessageHistoryAsync();
                    Debug.WriteLine($"[ChatsPage] Успешно присоединился к чату: {joinedChat.Name}");
                }
                else
                {
                    Debug.WriteLine($"[ChatsPage] Не удалось найти чат после присоединения");
                }
            }
            finally
            {
                Mouse.OverrideCursor = null;
            }
        }

        private async Task ShowCreateChatDialogAsync(UserObj targetUser)
        {
            var dialog = new CreateChatFromSearchDialog(
                targetUser.Id,
                targetUser.Name,
                targetUser.Login ?? "");

            dialog.Owner = Window.GetWindow(this);

            if (dialog.ShowDialog() == true)
            {
                Mouse.OverrideCursor = Cursors.Wait;
                try
                {
                    Debug.WriteLine($"[ChatsPage] Создаем чат с {targetUser.Name}, тип: {dialog.SelectedChatTypeId}");

                    // 1. Создаём TCS для ожидания ответа от сервера
                    var tcs = new TaskCompletionSource<Chat>(TaskCreationOptions.RunContinuationsAsynchronously);

                    // Локальный обработчик событий (временная подписка)
                    EventHandler<JsonElement> handler = null;
                    handler = (sender, json) =>
                    {
                        try
                        {
                            if (json.TryGetProperty("type", out var typeProp))
                            {
                                var msgType = typeProp.GetString();
                                Debug.WriteLine($"[ChatsPage] Получен тип ответа: {msgType}");

                                // Приватный чат создан
                                if (msgType == "PRIVATE_CHAT_CREATED" &&
                                    json.TryGetProperty("chat", out var chatElem))
                                {
                                    var newChat = JsonSerializer.Deserialize<Chat>(chatElem.ToString(), new JsonSerializerOptions
                                    {
                                        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                                        PropertyNameCaseInsensitive = true
                                    });
                                    if (newChat != null)
                                    {
                                        Debug.WriteLine($"[ChatsPage] Приватный чат создан: {newChat.Id}");
                                        tcs.TrySetResult(newChat);
                                    }
                                }
                                // Групповой чат создан с приглашением
                                else if (msgType == "CHAT_CREATED_AND_INVITED" &&
                                         json.TryGetProperty("chat", out var groupChatElem))
                                {
                                    var newChat = JsonSerializer.Deserialize<Chat>(groupChatElem.ToString(), new JsonSerializerOptions
                                    {
                                        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                                        PropertyNameCaseInsensitive = true
                                    });
                                    if (newChat != null)
                                    {
                                        Debug.WriteLine($"[ChatsPage] Групповой чат создан: {newChat.Id}");
                                        tcs.TrySetResult(newChat);
                                    }
                                }
                                // Чат уже существует - присоединяемся
                                else if (msgType == "CHAT_SELECTED" &&
                                         json.TryGetProperty("chatId", out var chatIdElem))
                                {
                                    var existingChatId = chatIdElem.GetInt32();
                                    Debug.WriteLine($"[ChatsPage] Чат {existingChatId} уже существует, присоединяемся...");

                                    _ = Task.Run(async () =>
                                    {
                                        try
                                        {
                                            await JoinChatAsync(existingChatId);
                                            Debug.WriteLine($"[ChatsPage] JOIN_CHAT отправлен для чата {existingChatId}");

                                            await Task.Delay(500);
                                            await LoadAvailableChatsAsync();

                                            var chat = AvailableChats.FirstOrDefault(c => c.Id == existingChatId);
                                            if (chat != null)
                                            {
                                                tcs.TrySetResult(chat);
                                            }
                                            else
                                            {
                                                await Task.Delay(1000);
                                                await LoadAvailableChatsAsync();
                                                chat = AvailableChats.FirstOrDefault(c => c.Id == existingChatId);
                                                if (chat != null)
                                                    tcs.TrySetResult(chat);
                                                else
                                                    tcs.TrySetException(new Exception("Не удалось найти чат после присоединения"));
                                            }
                                        }
                                        catch (Exception ex)
                                        {
                                            Debug.WriteLine($"[ChatsPage] Ошибка при присоединении: {ex.Message}");
                                            tcs.TrySetException(ex);
                                        }
                                    });
                                }
                                else if (msgType == "CHAT_CREATED_WITH_USER" &&
                                         json.TryGetProperty("chat", out var chatWithUserElem))
                                {
                                    var newChat = JsonSerializer.Deserialize<Chat>(chatWithUserElem.ToString(), new JsonSerializerOptions
                                    {
                                        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                                        PropertyNameCaseInsensitive = true
                                    });
                                    if (newChat != null)
                                    {
                                        Debug.WriteLine($"[ChatsPage] Чат создан (CHAT_CREATED_WITH_USER): {newChat.Id}");
                                        tcs.TrySetResult(newChat);
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine($"[ChatsPage] Ошибка в обработчике: {ex.Message}");
                        }
                    };

                    // Подписываемся на событие
                    MessageReceived += handler;

                    // 2. Отправляем запрос на создание чата
                    if (dialog.SelectedChatTypeId == 2) // Приватный чат
                    {
                        Debug.WriteLine($"[ChatsPage] Отправка CREATE_PRIVATE_CHAT для пользователя {targetUser.Id}");
                        await CreatePrivateChatAsync(targetUser.Id);
                    }
                    else // Групповой чат с приглашением
                    {
                        Debug.WriteLine($"[ChatsPage] Отправка CREATE_CHAT_AND_INVITE: '{dialog.ChatName.Trim()}', тип {dialog.SelectedChatTypeId}, пользователь {targetUser.Id}");
                        await CreateChatWithUserAsync(dialog.ChatName.Trim(), dialog.SelectedChatTypeId, targetUser.Id);
                    }

                    // 3. Ждём ответа (таймаут 15 секунд)
                    var timeoutTask = Task.Delay(15000);
                    var completedTask = await Task.WhenAny(tcs.Task, timeoutTask);

                    // Отписываемся
                    MessageReceived -= handler;

                    if (completedTask == timeoutTask)
                    {
                        Debug.WriteLine("[ChatsPage] Таймаут ожидания создания чата");
                        MessageBox.Show("Сервер не ответил. Попробуйте обновить список чатов вручную.",
                            "Таймаут", MessageBoxButton.OK, MessageBoxImage.Warning);
                        IsGlobalSearchMode = false;
                        SearchText = "";
                        await LoadAvailableChatsAsync();
                    }
                    else
                    {
                        var createdChat = await tcs.Task;
                        Debug.WriteLine($"[ChatsPage] Получен ответ, чат ID={createdChat.Id}");

                        IsGlobalSearchMode = false;
                        SearchText = "";

                        await LoadAvailableChatsAsync();
                        await Task.Delay(500);

                        var chat = AvailableChats.FirstOrDefault(c => c.Id == createdChat.Id);
                        if (chat != null)
                        {
                            SelectedChat = chat;
                            await LoadMessageHistoryAsync();
                            await MarkChatAsReadAsync(chat.Id);
                            Debug.WriteLine($"[ChatsPage] Чат {chat.Name} выбран, история загружена");
                        }
                        else
                        {
                            Debug.WriteLine("[ChatsPage] Чат не найден в списке после создания");
                            await Task.Delay(1000);
                            await LoadAvailableChatsAsync();
                            chat = AvailableChats.FirstOrDefault(c => c.Id == createdChat.Id);
                            if (chat != null)
                            {
                                SelectedChat = chat;
                                await LoadMessageHistoryAsync();
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[ChatsPage] Ошибка создания чата: {ex.Message}\n{ex.StackTrace}");
                    MessageBox.Show($"Не удалось создать чат: {ex.Message}", "Ошибка",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    Mouse.OverrideCursor = null;
                }
            }
            else
            {
                Debug.WriteLine($"[ChatsPage] Пользователь отменил создание чата");
            }
        }

        private async Task CreateChatWithUserAsync(string chatName, int chatTypeId, int invitedUserId)
        {
            try
            {
                Debug.WriteLine($"[ChatsPage] Создаем чат с пользователем {invitedUserId}, название: {chatName}, тип: {chatTypeId}");

                if (chatTypeId == 2) // Приватный чат
                {
                    await CreatePrivateChatAsync(invitedUserId);
                }
                else // Групповой чат
                {
                    var request = new
                    {
                        type = "CREATE_CHAT_AND_INVITE",
                        chatName = chatName,
                        chatTypeId = chatTypeId,
                        invitedUserId = invitedUserId
                    };

                    var requestJson = JsonSerializer.Serialize(request, new JsonSerializerOptions
                    {
                        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                    });

                    await GlobalMetods.SendJsonAsync(_ws, _cts, requestJson);
                    Debug.WriteLine($"[ChatsPage] Отправлен запрос на создание чата с приглашением");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка создания чата с пользователем: {ex.Message}");
                throw;
            }
        }

        private async Task JoinChatAsync(int chatId)
        {
            try
            {
                var request = new
                {
                    type = "JOIN_CHAT",
                    chatId = chatId
                };
                await GlobalMetods.SendJsonAsync(_ws, _cts, JsonSerializer.Serialize(request));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка присоединения: {ex.Message}");
            }
        }

        private async Task LeaveChatAsync(int chatId)
        {
            try
            {
                var request = new
                {
                    type = "LEAVE_CHAT",
                    chatId = chatId
                };
                await GlobalMetods.SendJsonAsync(_ws, _cts, JsonSerializer.Serialize(request));

                SafeInvoke(() =>
                {
                    var chatToRemove = AvailableChats.FirstOrDefault(c => c.Id == chatId);
                    if (chatToRemove != null)
                    {
                        AvailableChats.Remove(chatToRemove);
                        _displayedChatIds.Remove(chatId);
                    }

                    if (SelectedChat != null && SelectedChat.Id == chatId)
                    {
                        SelectedChat = null;
                        MessageHistory.Clear();
                        NotifyPropertyChanged(nameof(ChatTitle));
                        NotifyPropertyChanged(nameof(IsChatSelected));
                    }

                    FilterChats();
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка выхода: {ex.Message}");
            }
        }

        private async Task CreateSimpleChatAsync(string name, int chatTypeId = 1)
        {
            try
            {
                Debug.WriteLine($"[ChatsPage] Создание чата: '{name}', тип: {chatTypeId}");

                var request = new
                {
                    type = "CREATE_CHAT",
                    name = name,
                    chatTypeId = chatTypeId
                };

                var requestJson = JsonSerializer.Serialize(request, new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                });

                Debug.WriteLine($"[ChatsPage] Отправка запроса: {requestJson}");
                await GlobalMetods.SendJsonAsync(_ws, _cts, requestJson);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка создания чата: {ex.Message}");
            }
        }

        private async Task CreatePrivateChatAsync(int targetUserId)
        {
            try
            {
                var request = new
                {
                    type = "CREATE_PRIVATE_CHAT",
                    targetUserId = targetUserId
                };
                await GlobalMetods.SendJsonAsync(_ws, _cts, JsonSerializer.Serialize(request));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ChatsPage] Ошибка создания приватного чата: {ex.Message}");
            }
        }

        private void ShowCreateChatDialog()
        {
            var dialog = new Window
            {
                Title = "Создать чат",
                Width = 350,
                Height = 300,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = Window.GetWindow(this)
            };

            var stackPanel = new StackPanel { Margin = new Thickness(10) };
            var nameLabel = new TextBlock { Text = "Название чата:" };
            var nameTextBox = new TextBox { Margin = new Thickness(0, 5, 0, 10) };
            var typeLabel = new TextBlock { Text = "Тип чата:" };
            var typeComboBox = new ComboBox { Margin = new Thickness(0, 5, 0, 10) };
            typeComboBox.Items.Add(new ComboBoxItem { Content = "Групповой чат", Tag = 1 });
            typeComboBox.Items.Add(new ComboBoxItem { Content = "Приватный чат", Tag = 2 });
            typeComboBox.SelectedIndex = 0;

            var buttonStack = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var createButton = new Button { Content = "Создать", Width = 80, Margin = new Thickness(5, 0, 0, 0) };
            var cancelButton = new Button { Content = "Отмена", Width = 80 };

            buttonStack.Children.Add(cancelButton);
            buttonStack.Children.Add(createButton);
            stackPanel.Children.Add(nameLabel);
            stackPanel.Children.Add(nameTextBox);
            stackPanel.Children.Add(typeLabel);
            stackPanel.Children.Add(typeComboBox);
            stackPanel.Children.Add(buttonStack);
            dialog.Content = stackPanel;

            createButton.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(nameTextBox.Text))
                {
                    return;
                }

                var selectedItem = typeComboBox.SelectedItem as ComboBoxItem;
                int chatTypeId = selectedItem?.Tag as int? ?? 1;
                _ = CreateSimpleChatAsync(nameTextBox.Text.Trim(), chatTypeId);
                dialog.Close();
            };

            cancelButton.Click += (s, e) => dialog.Close();
            dialog.ShowDialog();
        }
        #endregion

        // ============================================================================================================
        // ЗАГРУЗКА ФАЙЛОВ
        // ============================================================================================================
        #region Файлы

        public void OnUserAvatarUpdated(int? newAvatarId)
        {
            if (_currentUser != null)
            {
                _currentUser.AvatarImageId = newAvatarId;
                // Обновляем список участников чата, чтобы аватар текущего пользователя обновился
                if (SelectedChat != null)
                    _ = LoadChatParticipantsAsync(SelectedChat.Id);
            }
        }

        private async Task LoadFileInfoAsync(MessageUserInChat msg)
        {
            if (msg.Message?.FileId == null) return;
            try
            {
                using var http = new HttpClient { BaseAddress = new Uri("http://localhost:812") };
                var response = await http.GetAsync($"/api/files/{msg.Message.FileId}/info");
                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    var info = JsonSerializer.Deserialize<FileInform>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (info != null)
                    {
                        var attachment = new FileAttachment
                        {
                            FileId = info.FileId,
                            FileName = info.FileName,
                            FileSize = info.FileSize
                        };

                        // Проверяем, скачан ли уже файл
                        string localPath = Path.Combine(_downloadFolder, info.FileName);
                        if (File.Exists(localPath))
                        {
                            attachment.LocalFilePath = localPath;
                        }

                        msg.File = attachment;
                        SafeInvoke(() => UpdateMessageHistoryDisplay());
                    }
                }
            }
            catch (Exception ex) { Debug.WriteLine($"[FileInfo] Исключение: {ex.Message}"); }
        }

        private async Task AttachFileAsync()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Выберите файл" };
            if (dlg.ShowDialog() == true)
            {
                var fileInfo = new FileInfo(dlg.FileName);
                const long maxFileSize = 10 * 1024 * 1024;
                if (fileInfo.Length > maxFileSize)
                {
                    MessageBox.Show($"Файл слишком большой. Максимальный допустимый размер: {maxFileSize / 1024 / 1024} МБ.",
                        "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".gif", ".txt", ".pdf", ".docx", ".xlsx" };
                if (!allowedExtensions.Contains(fileInfo.Extension.ToLower()))
                {
                    MessageBox.Show("Недопустимый тип файла. Разрешены: " + string.Join(", ", allowedExtensions),
                        "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                PendingFile = new FileAttachment
                {
                    FileName = fileInfo.Name,
                    FileSize = fileInfo.Length
                };
                // Для изображений сохраняем локальный путь для предпросмотра
                if (PendingFile.IsImage)
                    PendingFile.LocalFilePath = dlg.FileName;

                _pendingFilePath = dlg.FileName;
            }
        }

        private async Task<int?> UploadFileAsync(string filePath)
        {
            using var http = new HttpClient { BaseAddress = new Uri("http://localhost:812") };
            using var form = new MultipartFormDataContent();
            using var stream = File.OpenRead(filePath);
            form.Add(new StreamContent(stream), "file", Path.GetFileName(filePath));
            var response = await http.PostAsync("/api/upload", form);
            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<UploadResponse>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
                return result?.FileId;
            }
            else
            {
                var error = await response.Content.ReadAsStringAsync();
                throw new Exception(error);
            }
        }

        private async Task DownloadFileAsync(int fileId)
        {
            var message = MessageHistory.FirstOrDefault(m => m.File?.FileId == fileId);
            string fileName = message?.File?.FileName ?? $"file_{fileId}";
            string localPath = Path.Combine(_downloadFolder, fileName);

            if (File.Exists(localPath))
            {
                // Уже есть – просто открываем или показываем
                if (message?.File != null)
                {
                    message.File.LocalFilePath = localPath;
                    SafeInvoke(() => UpdateMessageHistoryDisplay());
                }
                SafeInvoke(() => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(localPath) { UseShellExecute = true }));
                return;
            }

            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Сохранить файл",
                FileName = fileName,
                InitialDirectory = _downloadFolder
            };
            if (dlg.ShowDialog() == true)
            {
                try
                {
                    Mouse.OverrideCursor = Cursors.Wait;
                    using var http = new HttpClient();
                    var bytes = await http.GetByteArrayAsync($"http://localhost:812/api/files/{fileId}");
                    await File.WriteAllBytesAsync(dlg.FileName, bytes);

                    // Сохраняем путь и обновляем UI
                    if (message?.File != null)
                    {
                        message.File.LocalFilePath = dlg.FileName;
                        SafeInvoke(() => UpdateMessageHistoryDisplay());
                    }

                    SafeInvoke(() => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dlg.FileName) { UseShellExecute = true }));
                }
                catch (Exception ex) { MessageBox.Show("Ошибка скачивания: " + ex.Message); }
                finally { Mouse.OverrideCursor = null; }
            }
        }
        #endregion

        // ============================================================================================================
        // СОБЫТИЯ UI
        // ============================================================================================================
        #region UI-события
        private void MessageScrollViewer_PreviewMouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            DependencyObject current = e.OriginalSource as DependencyObject;
            while (current != null)
            {
                if (current is FrameworkElement fe && fe.DataContext is MessageUserInChat msg)
                {
                    ReplyingToMessage = msg;
                    e.Handled = true;
                    return;
                }
                current = VisualTreeHelper.GetParent(current);
            }
        }

        private void CancelReply_Click(object sender, RoutedEventArgs e)
        {
            ReplyingToMessage = null;
        }

        private void ReferredMessage_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.DataContext is MessageUserInChat msg && msg.IdMessagesReferred.HasValue)
            {
                var target = MessageHistory.FirstOrDefault(m => m.IdMessage == msg.IdMessagesReferred.Value);
                if (target != null)
                {
                    var container = MessagesItemsControl.ItemContainerGenerator.ContainerFromItem(target) as FrameworkElement;
                    container?.BringIntoView();
                }
            }
        }

        private void TextBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                if (sender is TextBox textBox && SendMessageCommand.CanExecute(null))
                {
                    SendMessageCommand.Execute(null);
                    e.Handled = true;
                }
            }
        }

        private void OpenSettings_Click(object sender, RoutedEventArgs e)
        {
            var settingsWindow = new Dialogs.SettingsWindow();
            settingsWindow.Owner = Window.GetWindow(this);
            if (settingsWindow.ShowDialog() == true)
            {
                // Обновляем путь для текущей сессии
                _downloadFolder = AppSettings.Load().DownloadFolder;
            }
        }

        private void OpenAdminPanel_Click(object sender, RoutedEventArgs e)
        {
            var adminWindow = new AdminPanelWindow();
            adminWindow.Owner = Window.GetWindow(this);
            adminWindow.ShowDialog();
        }
        #endregion

        // ============================================================================================================
        // ВСПОМОГАТЕЛЬНЫЕ КЛАССЫ
        // ============================================================================================================
        #region Вспомогательные классы

        private void NotifyPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
            if (propertyName == nameof(SelectedChat))
            {
                IsUserPanelVisible = false;
                UserSearchResults?.Clear();
                UserSearchStatus = "";
            }
        }

        public class ChatParticipantViewModel
        {
            public int UserId { get; set; }
            public string FullName { get; set; }
            public int? AvatarImageId { get; set; }
        }

        public class RelayCommand : ICommand
        {
            private readonly Action _execute;
            private readonly Func<bool> _canExecute;

            public event EventHandler CanExecuteChanged
            {
                add { CommandManager.RequerySuggested += value; }
                remove { CommandManager.RequerySuggested -= value; }
            }

            public RelayCommand(Action execute, Func<bool> canExecute = null)
            {
                _execute = execute ?? throw new ArgumentNullException(nameof(execute));
                _canExecute = canExecute;
            }

            public bool CanExecute(object parameter) => _canExecute?.Invoke() ?? true;
            public void Execute(object parameter) => _execute();
        }

        public class RelayCommand<T> : ICommand
        {
            private readonly Action<T> _execute;
            private readonly Func<T, bool> _canExecute;

            public event EventHandler CanExecuteChanged
            {
                add { CommandManager.RequerySuggested += value; }
                remove { CommandManager.RequerySuggested -= value; }
            }

            public RelayCommand(Action<T> execute, Func<T, bool> canExecute = null)
            {
                _execute = execute ?? throw new ArgumentNullException(nameof(execute));
                _canExecute = canExecute;
            }

            public bool CanExecute(object parameter) =>
                _canExecute == null || _canExecute(parameter is T t ? t : default);

            public void Execute(object parameter)
            {
                if (parameter is T t)
                    _execute(t);
            }
        }
        #endregion
    }
}