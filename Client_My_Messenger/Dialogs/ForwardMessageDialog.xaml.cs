using Client_My_Messenger.Models;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Client_My_Messenger.Dialogs
{
    public partial class ForwardMessageDialog : Window, INotifyPropertyChanged
    {
        private List<Chat> _chats;
        public List<Chat> Chats
        {
            get => _chats;
            set { _chats = value; OnPropertyChanged(); }
        }

        private Chat _selectedChat;
        public Chat SelectedChat
        {
            get => _selectedChat;
            set { _selectedChat = value; OnPropertyChanged(); }
        }

        public ForwardMessageDialog(List<Chat> chats)
        {
            InitializeComponent();
            Chats = chats;
            DataContext = this;
        }

        private void ChatsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            SelectedChat = ChatsListBox.SelectedItem as Chat;
            CommandManager.InvalidateRequerySuggested();
        }

        private void ChatsListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is FrameworkElement fe && fe.DataContext is Chat chat)
            {
                SelectedChat = chat;
                DialogResult = true;
                Close();
            }
        }

        private void Forward_Click(object sender, RoutedEventArgs e)
        {
            if (SelectedChat != null)
            {
                DialogResult = true;
                Close();
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}