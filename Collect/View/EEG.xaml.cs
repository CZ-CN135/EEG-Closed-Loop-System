using GalaSoft.MvvmLight.Threading;
using SciChart.Charting.Model.DataSeries;
using SciChart.Charting.Visuals.Axes;
using SciChart.Charting.Visuals.RenderableSeries;
using SciChart.Data.Model;
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Ports;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Collect.View
{
    /// <summary>
    /// EEG.xaml 的交互逻辑
    /// </summary>
    public partial class EEG : Page
    {
        //调用外部dll
        [DllImport("SciChart.Show.dll")]
        public static extern int WriteEdf_File_multifile(int id, string filename, int number_of_signals, int number_of_each_data_record);
        [DllImport("SciChart.Show.dll")]
        public static extern unsafe int WriteEdf_WriteData_multifile(int id, double* data);
        [DllImport("SciChart.Show.dll")]
        public static extern int WriteEdf_Finish_multifile(int id);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void DeleRecvFun(int count);

        [DllImport("DeviceSetting.dll")]
        private static extern int OpenDevice(DeleRecvFun fun, int value);
        [DllImport("DeviceSetting.dll")]
        private static extern int CloseDevice();
        [DllImport("DeviceSetting.dll")]
        private static extern int SetValue(int value);

        private static DeleRecvFun drf;

        int g_channels = 8;

        SerialControl ecg_control = new SerialControl();

        const int CN = 8;

        //const int NL = 3;
        //double[] NUM = new double[] { 0.9636538841655, -1.560333397539, 0.9636538841655 };
        //const int DL = 3;
        //double[] DEN = new double[] { 1, -1.560333397539, 0.927307768331 };

        const int NL = 5;
        double[] NUM = new double[] { 0.9480807851293,   -3.070235355059,    4.381800263529,   -3.070235355059,
     0.9480807851293 };
        const int DL = 5;
        double[] DEN = new double[] { 1,   -3.152118327708,    4.379102839633,    -2.98835238241,
     0.8988589941553 };

        //二维动态数组,5行的数组
        double[][] buffer_in = new double[CN][];
        double[][] buffer_out = new double[CN][];

        double[] g_correct = new double[] { -23.581712, -20.9964171, -25.14858766, -20.86474412, -17.23367506, -23.1232183,
            -23.07801493, -22.6183719, -27.07592633, -21.00005965, -20.46724625, -20.74835414, -18.00185734, -21.13283581,
            -20.07800238, -20.26183012, -25.32642914, -1.094870871, -25.87697525, -29.91714316, -26.12149297, -16.10396041,
            -21.42748673, -22.36342259, -25.73750051, -24.72209132, -27.51651762, -24.88180281, -20.63316769, -20.24555302,
            -23.13314301, -29.52454332 };
        double[][] save_data_buffer = new double[500][];
        int buffer_save_index = 0;
        short[][] eeg_data_buffer = new short[8][];
        short[] eeg_data = new short[8];
        int buffer_index = 0;
        short g_ecg_data = 0;
        int g_old_ecg_time = 0;
        double g_scale = 1;
        //IIR滤波
        double iir(double din, int c)
        {
            //for(int c=0;c<CN;c++)
            for (int i = 0; i < NL - 1; i++)
                buffer_in[c][i + 1] = buffer_in[c][i];
            //for(int c=0;c<CN;c++)
            buffer_in[c][0] = din;
            //for(int c=0;c<CN;c++)
            //{
            double value = 0;
            for (int i = 0; i < NL; i++)
                value += buffer_in[c][i] * NUM[i];
            for (int i = 1; i < DL; i++)
                value -= buffer_out[c][i - 1] * DEN[i];
            for (int i = 0; i < DL - 1; i++)
                buffer_out[c][i + 1] = buffer_out[c][i];
            buffer_out[c][0] = value;
            //}
            return value;
        }

        string localIp = "127.0.0.1";
        int localPort = 45555;
        string remoteIp = "127.0.0.1";
        int remotePort = 45552;

        UdpClient udpsti = new UdpClient();
        //存储远程端点
        IPEndPoint remoteIpep;
        UdpClient udpdata = new UdpClient();

        public EEG()
        {

            //8行5列数组,CN=8,DN=5
            for (int i = 0; i < CN; i++)
            {
                buffer_in[i] = new double[NL];
                buffer_out[i] = new double[DL];
            }
            //buffer_in所有元素初始化为0
            for (int i = 0; i < CN; i++)
            {
                for (int j = 0; j < NL; j++)
                    buffer_in[i][j] = 0;
                for (int j = 0; j < DL; j++)
                    buffer_out[i][j] = 0;
            }
            InitializeComponent();

            //用于初始化与UI线程相关，用于管理UI线程的类
            DispatcherHelper.Initialize();
            CreateChart();

            try
            {
                //将udpdata绑定到本地IP地址127.0.0.1和端口localPort
                udpdata.Connect("127.0.0.1", localPort);
                //解析字符串"127.0.0.1"为IP地址
                IPAddress ip = IPAddress.Parse("127.0.0.1");
                //定义由IP地址和端口号组成的网络端点
                IPEndPoint remoteIpep = new IPEndPoint(ip, remotePort);
                udpsti = new UdpClient(remoteIpep);



            }
            catch (Exception)
            {
                //MessageBox.Show("错误", "请检查网络");
            }


        }
        //停止采集
        public void StopEEGDataCollection()
        {
            ecg_control.Stop();
            ecg_control.EcgEvent -= uav_control_CmdEvent;
            WriteEdf_Finish_multifile(0);

        }

        XyDataSeries<double, double>[] lineData;
        private double g_index = 0;
        private int channel_num = 8;

        private void CreateChart()
        {
            // Create the chart surface
            //var sciChartSurface = new SciChartSurface();

            // Create the X and Y Axis
            var xAxis = new NumericAxis() { AxisTitle = "Time (second)", VisibleRange = new DoubleRange(0, 10) };
            var yAxis = new NumericAxis() { AxisTitle = "Value", Visibility = Visibility.Visible, VisibleRange = new DoubleRange(-10000, 10000) };

            sciChartSurface.XAxis = xAxis;
            sciChartSurface.YAxis = yAxis;

            //

            // 创建 XyDataSeries 来托管图表的数据
            lineData = new XyDataSeries<double, double>[8];
            for (int i = 0; i < 8; i++)
            {
                //据系列可以存储的最大数据点数为5000，先进先出（FIFO）
                lineData[i] = new XyDataSeries<double, double>() { FifoCapacity = 5000 };
            }

            for (int i = 0; i < 8; i++)
            {
                //8行100列
                eeg_data_buffer[i] = new short[100];
            }
            for (int i = 0; i < 500; i++)
            {
                //500行33列
                save_data_buffer[i] = new double[33];
            }

            //for (int j = 0; j < channel_num; j++)
            //{
            //    for (int i = 0; i < 1000; i++)
            //    {
            //        lineData[j].Append(i/100, Math.Sin(i * 0.1)+j);
            //    }
            //}
            // 添加8条曲线
            for (int i = 0; i < channel_num; i++)
            {
                var lineSeries = new FastLineRenderableSeries()
                {
                    Stroke = Colors.White,
                    StrokeThickness = 1,
                    AntiAliasing = true,
               
                };
                sciChartSurface.RenderableSeries.Add(lineSeries);

            }
            sciChartSurface.RenderableSeries[1].IsVisible = false;
            sciChartSurface.RenderableSeries[2].IsVisible = false;
            sciChartSurface.RenderableSeries[3].IsVisible = false;
            //XyScatterRenderableSeries ScatterSeries = new XyScatterRenderableSeries();
            // 将数据分配给8条曲线
            for (int i = 0; i < channel_num; i++)
            {
                sciChartSurface.RenderableSeries[i].DataSeries = lineData[i];
            }
            
            sciChartSurface.XAxis.VisibleRange = ComputeXAxisRange(0);

            // Start a timer to update our data
            double phase = 0.0;
            //回调将在渲染阶段执行，这通常是在 UI 线程上执行动画或其他视觉效果时的最佳时机。
            var timer = new DispatcherTimer(DispatcherPriority.Render);
            //10ms更新数据,向每个通道添加偏移的正弦曲线
            timer.Interval = TimeSpan.FromMilliseconds(10);
            timer.Tick += (s, e) =>
            {
                // SuspendUpdates() ensures the chart is frozen
                // while you do updates. This ensures best performance

                //每个通道将生成10个数据点
                for (int i = 0; i < 10; i++)
                {
                    for (int j = 0; j < channel_num; j++)
                    {
                        //8个通道配置不同正弦波图
                        // Updates the Y value at index i
                        lineData[j].Append(g_index, Math.Sin(g_index * 0.1 + phase) + j);//.Update(i, Math.Sin(i * 0.1 + phase)+j);
                    }
                    g_index += 1.0 / 100;
                }
                phase += 0.01;

                sciChartSurface.XAxis.VisibleRange = ComputeXAxisRange(g_index);
            };
            //timer.Start();
        }
        private const double WindowSize = 10;
        private static DoubleRange ComputeXAxisRange(double t)
        {
            if (t < WindowSize)
            {
                return new DoubleRange(0, WindowSize);
            }
            //t 值向上取整到最接近的整数
            return new DoubleRange(Math.Ceiling(t) - WindowSize + 5, Math.Ceiling(t) + 5);
        }
        private void btn_scan_Click(object sender, RoutedEventArgs e)
        {

            GetSerialPorts();

        }

        void GetSerialPorts()
        {
            string filePath = "setting.ini";
            string content = "";
            try
            {
                using (StreamReader reader = new StreamReader(filePath))
                {
                    content = reader.ReadLine();
                }
            }
            catch (FileNotFoundException)
            {
                content = "";
            }
            catch (Exception)
            {
                return;
            }

            comboBox_uav.Items.Clear();
            //检查是否含有串口  
            string[] str = SerialPort.GetPortNames();
            if (str == null)
            {
                //MessageBox.Show("本机没有串口！", "Error");
                return;
            }

            //添加串口项目  
            foreach (string s in System.IO.Ports.SerialPort.GetPortNames())
            {//获取有多少个COM口  
                comboBox_uav.Items.Add(s);
                //显示虚拟串口
                if (s == content)
                {
                    comboBox_uav.SelectedItem = s;
                }
            }
        }
        //开始按钮
        private void button_install_ecg_Click(object sender, RoutedEventArgs e)
        {
            if (comboBox_uav.SelectedItem != null)
            {
                //comboBox_gyroscope1.SelectedItem.ToString()
                bool is_open = ecg_control.Start(comboBox_uav.SelectedItem.ToString());
                if (is_open == false)
                {
                    return;
                }

                string filePath = "setting.ini";
                try
                {
                    using (StreamWriter writer = new StreamWriter(filePath))
                    {
                        writer.WriteLine(comboBox_uav.SelectedItem.ToString());
                    }
                }
                catch (Exception)
                {

                }


                ecg_control.EcgEvent += new EcgEventHandler(uav_control_CmdEvent);
                button_install_ecg.IsEnabled = false;
                button_uninstall_ecg.IsEnabled = true;

                string directoryPath = "Record";
                if (!Directory.Exists(directoryPath))
                {
                    Directory.CreateDirectory(directoryPath);
                }

                string date = "Record-" + DateTime.Now.Year.ToString("0000") + DateTime.Now.Month.ToString("00") + DateTime.Now.Day.ToString("00") + "-" + DateTime.Now.Hour.ToString("00") + DateTime.Now.Minute.ToString("00") + DateTime.Now.Second.ToString("00");
                string edf_file_name = "Record\\" + date + ".edf";
                WriteEdf_File_multifile(0, edf_file_name, g_channels + 1, 500);
            }
            else
            {
            }
        }
        //停止按钮
        private void button_uninstall_ecg_Click(object sender, RoutedEventArgs e)
        {
            ecg_control.Stop();
            ecg_control.EcgEvent -= uav_control_CmdEvent;

            button_install_ecg.IsEnabled = true;
            button_uninstall_ecg.IsEnabled = false;

            WriteEdf_Finish_multifile(0);
        }



        void uav_control_CmdEvent(object sender, EcgEventArgs e)
        {
            Stopwatch stopwatch2 = new Stopwatch();
            stopwatch2.Start();
            //if (e.type == 0xf1)
            //{
            //    Buffer.BlockCopy(e.value, 4, eeg_data, 0, 16);

            //}
            //if (e.type == 0xf2)
            //{
            //    Buffer.BlockCopy(e.value, 4, eeg_data, 16, 16);
            //}
            //if (e.type == 0xF3)
            //{
            //    Buffer.BlockCopy(e.value, 4, eeg_data, 16*2, 16);
            //}
            if (e.type == 0xf1)
            {

                udpdata.Send(e.value, e.value.Length);
                //udpdata.Send(e.value, 100);
                //从 e.value 数组的第4个字节开始复制
                Buffer.BlockCopy(e.value, 4, eeg_data, 0, 16);
                foreach (short value in eeg_data)
                {
                    Console.WriteLine(value);
                }

                //校正数据
                for (int i = 0; i < 8; i++)
                {

                    //if (g_index >= 2)
                    //    g_index == 2;

                    double temp = (Convert.ToDouble(eeg_data[i])) - g_correct[i] * 10;
                    //double temp = iir(Convert.ToDouble(eeg_data[i]), i) - g_correct[i] * 10;

                    if (temp > 32767)
                        temp = 32767;
                    if (temp < -32768)
                        temp = -32768;
                    eeg_data_buffer[i][buffer_index] = Convert.ToInt16(temp);
                    save_data_buffer[buffer_save_index][i] = temp - g_correct[i] * 10;
                }


                buffer_index++;
                buffer_save_index++;
                //eeg_data_buffer为8行50列时
                buffer_index %= 50;
                
                if (buffer_index == 49)
                {

                    for (int j = 0; j < 50; j++)
                    {
                        for (int i = 0; i < 8; i++)
                        {
                            // Updates the Y value at index i
                            lineData[i].Append(g_index, eeg_data_buffer[i][j] * 0.1 * g_scale + 1500 - i * 100);//.Update(i, Math.Sin(i * 0.1 + phase)+j);
                            
                        }
                        g_index += 1.0 / 500;
                    }

                }
                //buffer_save_index为500行8列
                buffer_save_index %= 500;
                if (buffer_save_index == 499)
                {
                    unsafe
                    {
                        for (int k = 0; k < 500; k++)
                        {
                            fixed (double* p = save_data_buffer[k])
                            {
                                if (0 != WriteEdf_WriteData_multifile(0, p))
                                {
                                    //write file failed
                                    //int a = 0;
                                }
                            }
                        }
                    }
                }
                if (Convert.ToInt32(g_index) - g_old_ecg_time > 4 || Convert.ToInt32(g_index) < WindowSize)
                {
                    g_old_ecg_time = Convert.ToInt32(g_index);
                    if (Convert.ToInt32(g_index) < WindowSize)
                        g_old_ecg_time = Convert.ToInt32(WindowSize - 5);
                    this.Dispatcher.BeginInvoke((Action)delegate ()
                    {
                        sciChartSurface.XAxis.VisibleRange = ComputeXAxisRange(g_old_ecg_time);
                    });
                }


                byte[] bytRecv;
                //如果没有接收到闭环算法传来数据
                if (udpsti.Available == 0)
                {
                    bytRecv = new byte[] { 48 };
                }
                else
                {
                    bytRecv = udpsti.Receive(ref remoteIpep);
                    while (udpsti.Available > 1)
                    {
                        if (bytRecv[0] != 48)
                        { break; }
                        bytRecv = udpsti.Receive(ref remoteIpep);
                    }
                }
                //直到没有接收到48
                if (bytRecv[0] != 48)
                {
                    //发送外触发
                    int dyy = udpsti.Available;
                    byte[] DataSend = new byte[] { 1, 13, 10 };
                    ecg_control.comm_DataSend(DataSend);
                }


            }
            stopwatch2.Stop();
            TimeSpan elapsed = stopwatch2.Elapsed;
            Console.WriteLine($"总执行时间: {elapsed.TotalMilliseconds} 毫秒");
        }

        private void ComboBox_amplitude_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (comboBox_amplitude.SelectedIndex == 0)
                g_scale = 0.1;
            if (comboBox_amplitude.SelectedIndex == 1)
                g_scale = 0.5;
            if (comboBox_amplitude.SelectedIndex == 2)
                g_scale = 1.0;
            if (comboBox_amplitude.SelectedIndex == 3)
                g_scale = 5.0;
            if (comboBox_amplitude.SelectedIndex == 4)
                g_scale = 10.0;
            if (comboBox_amplitude.SelectedIndex == 5)
                g_scale = 100.0;
        }

    }
}
