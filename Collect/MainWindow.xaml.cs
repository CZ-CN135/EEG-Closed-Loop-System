using Collect.View;
using System.Collections.Generic;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Linq;
using System.Windows.Controls.Primitives;

namespace Collect
{
    /// <summary>
    /// MainWindow.xaml 的交互逻辑
    /// </summary>
    public partial class MainWindow : Window
    {
      
        Page page2 = new View.EEG();
   
        Page page4 = new View.Closed_Loop();

   
        public MainWindow()
        {

            InitializeComponent();


        }
        private static readonly Dictionary<Type, Page> bufferedPages =
        new Dictionary<Type, Page>();
        
        private void ListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            contentControl.Content = null;
            // 获取选中的ListBoxItem
            var selectedItems = listbox.SelectedItems.Cast<ListBoxItem>().ToList();

            // 根据选中的ListBoxItem数量显示对应的页面
            switch (selectedItems.Count)
            {
                case 1:
                    ShowSinglePage(selectedItems[0]);
                    break;
                case 2:
                    ShowTwoPages(selectedItems);
                    break;
                default:
                    contentControl.Content = null;
                    break;
            }
        }

        // 显示单个页面
        private void ShowSinglePage(ListBoxItem item)
        {
            var tag = item.Tag.ToString();
            switch (tag)
            {
                case "EEG":
                    contentControl.Content = page2;
                    break;
                case "Closed_Loop":
                    contentControl.Content = page4;
                    break;
            }
        }

        // 显示两个页面
        private void ShowTwoPages(List<ListBoxItem> items)
        {
            var stackPanel = new StackPanel();
            stackPanel.Orientation=Orientation.Horizontal;
            foreach (var item in items)
            {
                var tag = item.Tag.ToString();
                switch (tag)
                {
                    case "EEG":
                        stackPanel.Children.Add(new Frame { Content = page2 });
                        break;
     
                    case "Closed_Loop":
                        stackPanel.Children.Add(new Frame { Content = page4 });
                        break;
                }
            }
            contentControl.Content=stackPanel;
        }

        
        

        private void Window_Closed(object sender, EventArgs e)
        {
            //Application.Current.Shutdown();
            Environment.Exit(0);


        }
    }
}
