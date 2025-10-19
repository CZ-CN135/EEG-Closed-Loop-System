using System;
using System.ComponentModel;
using System.Net.Sockets;
using System.Net;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using ScottPlot;
using System.Threading;
using System.Numerics;
using Accord.Math;
using Accord.Statistics;

namespace Collect.View
{
    /// <summary>
    /// Closed_Loop.xaml 的交互逻辑
    /// </summary>
    public partial class Closed_Loop : Page
    {

        readonly ScottPlot.Plottables.DataStreamer[] streamers=new ScottPlot.Plottables.DataStreamer[8];
        //readonly WpfPlot formsPlot1 = new WpfPlot();
        //readonly ScottPlot.Plottables.DataStreamer Streamer1;
        //readonly ScottPlot.Plottables.DataStreamer Streamer2;
        //readonly ScottPlot.Plottables.DataStreamer Streamer3;


        public Closed_Loop()
        {

            
            InitializeComponent();
            for(int i=0; i < streamers.Length; i++)
            {
                streamers[i]= formsPlot1.Plot.Add.DataStreamer(5000);
            }
            //Streamer1 = formsPlot1.Plot.Add.DataStreamer(5000);
            //Streamer2 = formsPlot1.Plot.Add.DataStreamer(5000);
            //Streamer3 = formsPlot1.Plot.Add.DataStreamer(5000);
            for (int  i = 0; i < 8;i++)
            {
                yy[i]=new double[500];
            }
            for(int i = 0;i < 8; i++)
            {
                yy1[i]=new double[600];
                yy2[i]=new double[600];
            }
            formsPlot1.Interaction.Disable();
        }
        // 全局变量

        double x = 0;
        double y = 0;
        double y1 = 0;

        //
        int flagsti = 0;

        readonly double[][] yy = new double[8][];//滤波前
        readonly double[][] yy1 = new double[8][];//反向滤波
        readonly double[][] yy2 = new double[8][];//正向滤波
        readonly double[] yy3 = new double[256];//相位计算
        int yy_index = 0;


        const int NL = 5;
        double[] BB = new double[5] { 0.00235720877285232, 0, -0.00471441754570465, 0, 0.00235720877285232 }; //0.002357, 0, -0.004714, 0, 0.002357 

        const int DL = 5;
        double[] AA = new double[5] { 1, -3.84341850795650, 5.55536743797448, -3.57936752958791, 0.867472133791667 };


        double[] buffer_in = new double[5];
        double[] buffer_out = new double[5];

        private double iir(double din)
        {

            for (int i = 0; i < NL - 1; i++)
                buffer_in[4 - i] = buffer_in[3 - i];
            buffer_in[0] = din;
            double value = 0;

            for (int i = 0; i < NL; i++)
                value += buffer_in[i] * BB[i];
            for (int i = 1; i < DL; i++)
                value -= buffer_out[i - 1] * AA[i];

            for (int i = 0; i < DL - 1; i++)
                buffer_out[4 - i] = buffer_out[3 - i];
            buffer_out[0] = value;

            return value;
        }

        string localIp = "127.0.0.1";
        int localPort = 45552;
        int remotePort = 45555;

        UdpClient udplfp = new UdpClient();
        IPEndPoint remoteIpep;
        UdpClient udpsti = new UdpClient();



        BackgroundWorker backgroundWorker1 = new BackgroundWorker();

        private void Page_Loaded(object sender, RoutedEventArgs e)
        {


            checkBox1.IsChecked=true;

            //Streamer1.LegendText = "raw signl";
            //Streamer2.LegendText = "target signl";
            //Streamer3.LegendText = "stimulation";

            formsPlot1.Plot.ShowLegend();
            formsPlot1.Plot.Axes.SetLimits(0, 5000, -100, 100);

            //Streamer1.ManageAxisLimits = true;
            //Streamer2.ManageAxisLimits = false;
            //Streamer3.ManageAxisLimits = false;

            double[] tickPositions = { 0, 500, 1000, 1500, 2000, 2500, 3000, 3500, 4000, 4500, 5000 };
            string[] tickLabels = { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10s" };
            formsPlot1.Plot.Axes.Bottom.SetTicks(tickPositions, tickLabels);


            

            this.textBox1.Text = "1";//通道
            this.textBox3.Text = "10";//刺激周期
            this.textBox4.Text = "1";//检测刺激时长
            this.textBox5.Text = "100";//总时长
            this.textBox6.Text = "1";//刺激数量
            //this.comboBox1.SelectedItem = "theta波峰";//刺激模式
            this.comboBox1.Text = "theta波峰";
            this.textBox7.Text = "0";//检测刺激时长


            try
            {
                IPAddress ip = IPAddress.Parse(localIp);
                IPEndPoint remoteIpep = new IPEndPoint(ip, remotePort);
                udplfp = new UdpClient(remoteIpep);
                udpsti.Connect(localIp, localPort);
            }
            catch (Exception )
            {
               
            }
            this.textBox2.Text="初始化完成\r\n";


            backgroundWorker1.WorkerReportsProgress = true;
            backgroundWorker1.WorkerSupportsCancellation = true;

            backgroundWorker1.DoWork += new DoWorkEventHandler(processLFP);
            backgroundWorker1.ProgressChanged += new ProgressChangedEventHandler(BackgroundWorker1_ProgressChanged);
            backgroundWorker1.RunWorkerCompleted += new RunWorkerCompletedEventHandler(BackgroundWorker1_RunWorkerCompleted);

        }
        int reccc;
        int ch = 1;
        bool BGW = true;
        byte[] bytRecv1 = new byte[1024];
        private void button1_Click(object sender, RoutedEventArgs e)
        {
            ch = int.Parse(this.textBox1.Text);
            coryy = 0;
            n_index = 0;
            if (BGW)
            {
                //udplfp.Close();
                while (udplfp.Available > 1)
                { 
                    bytRecv1 = udplfp.Receive(ref remoteIpep); 
                }
                //int dyy = udplfp.Available;
                backgroundWorker1.RunWorkerAsync();
                BGW = false;
            }

            this.textBox2.AppendText("接收数据\r\n");
        }

        private void BackgroundWorker1_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            BGW = true;
            ss = 0;
            x = 0;
            this.textBox2.AppendText("停止\r\n");
        }

        int oversti = 1;
        int overcycle = 0;
        int allnumsti = 0;
        int cyclenumsti = 0;


        void BackgroundWorker1_ProgressChanged(object sender, ProgressChangedEventArgs e)
        {
            formsPlot1.Refresh();

            if ((tttime >= ttime) & (oversti == 1))
            {
                this.textBox2.AppendText("刺激结束\r\n");
                this.textBox2.AppendText("共进行" + "" + Convert.ToString(cyclenumsti) + "" + "组," + "" + Convert.ToString(allnumsti) + "" + "次刺激,耗时" + "" + this.textBox5.Text + "" + "s\r\n");
                oversti = 0;
            }
            if ((ttcycle >= tsti) & (overcycle == 1) & (tttime < ttime))
            {
                this.textBox2.AppendText("已完成第");
                this.textBox2.AppendText(Convert.ToString(cyclenumsti) + "" + "组刺激\r\n");
                textBox2.ScrollToEnd();
                overcycle = 0;

                ss = 0;
            }

        }
        int plotre = 0;
        double coryy = 0;
        double[] pha = new double[256];
        short[] sdata_all = new short[8];
        int[] n_index_all=new int[8];
        int[] yy_index_all=new int[8];
        string u;
        double y0 = 0;
        int n_index = 0;
        private void processLFP(object sender, DoWorkEventArgs e)
        {
            while (true)
            {
                if (backgroundWorker1.CancellationPending)
                {
                    e.Cancel = true;
                    return;
                }
                //没读到数据时
                if (udplfp.Available == 0)
                {
                    //y = 0;
                    //x--;
                    reccc = 0;
                    int dyy = udplfp.Available;
                    Thread.Sleep(1);
                    continue;

                }
                else
                {
                    reccc = 1;
                    byte[] bytRecv = udplfp.Receive(ref remoteIpep);
                    //接收到bytRecv的字数除以2向上取整
                    short[] sdata = new short[8];
                    Buffer.BlockCopy(bytRecv, 4, sdata, 0, 16);
                    //Buffer.BlockCopy(bytRecv, 0, sdata, 0, bytRecv.Length);
                    int dyy = udplfp.Available;
                    sdata_all = sdata;
                    //y = Convert.ToDouble(sdata[ch - 1]);
                }
                for(int a = 0; a < 8; a++)
                {
                    y = Convert.ToDouble(sdata_all[a]);
                    n_index_all[a]++;
                    y0 = y - coryy;
                    //Streamer1.Add(y0);
                    //处理缓存
                    if (yy_index_all[a] < 500)
                    {
                        yy[a][yy_index_all[a]] = y0;
                        yy_index_all[a]++;
                    }
                    else
                    {
                        for (int i = 0; i < 499; i++)
                            yy[a][i] = yy[a][i + 1];
                        yy[a][499] = y0;
                    }
                    if (yy_index_all[a] == 500 & coryy == 0)
                    { coryy = yy[a].Mean(); }
                    //反向滤波
                    for (int i = 0; i < 600; i++)
                    {
                        if (i < 50)
                        { yy1[a][i] = iir(yy[a][499] - yy[a].Mean()); }//iir(2 * yy[499] - yy[i + 449]); }
                        else if (i < 550)
                        { yy1[a][i] = iir(yy[a][549 - i] - yy[a].Mean()); }
                        else
                        { yy1[a][i] = iir(yy[a][0] - yy[a].Mean()); }//{ yy1[i] = iir(2 * yy[0] - yy[i - 549]); }
                    }
                    //反反向滤波
                    for (int i = 0; i < 600; i++)
                        yy2[a][i] = iir(yy1[a][599 - i]);

                    y1 = yy2[a][yy_index_all[a] - 1 + 50];
                    //y1 = iir(y);
                    if (y1 > 32767)
                        y1 = 32767;
                    if (y1 < -32767)
                        y1 = -32767;
                    ////相位
                    //for (int i = 0; i < 256; i++)
                    //    yy3[i] = yy2[i + 294];

                    //pha = FHTHilbert(yy3);

                    //if (ss == 1)//按下开始键,等待一个周期
                    //{ x = x < tcycle ? x + 1 : x; }
                    streamers[a].Add(y1);
                    
                    //u = (x == tcycle) ? stimulation(pha[255], yy3[255]) : "0";//前一个周期不刺激

                    //Byte[] sendBytes = Encoding.ASCII.GetBytes(u);
                    //if (reccc == 1)
                    //{
                    //    udpsti.Send(sendBytes, sendBytes.Length);
                    //    reccc = 0;
                    //}
                    //Streamer3.Add(flagsti * 32767);
                    ////Streamer3.Data.Data.Mean();
                    //plotre = plotre + 1;
                    //if (plotre % 25 == 0)
                    //{
                    //    Thread.Sleep(1);
                    //}
                    //if (plotre >= 49)
                    //{
                    //    backgroundWorker1.ReportProgress(plotre, e);
                    //    plotre = 0;


                    //}
                }
                formsPlot1.Refresh();
               
            }


        }
        private void button3_Click(object sender, RoutedEventArgs e)
        {
            BGW = true;
            ss = 0;
            x = 0;
            backgroundWorker1.CancelAsync();

        }
        int tdead = 100;
        double tcycle = 10 * 500;
        double tsti = 1 * 500;
        double ttime = 1 * 500;
        double numsti = 1;
        int stitype;


        int ttdead = 0;
        int ttcycle = 0;
        int sttdead = 0;
        int tttime = 0;
        int tnumsti = 0;

        double thsti = 2;

        int ss = 0;
        private void button2_Click(object sender, RoutedEventArgs e)
        {
            //刺激初始化
            tcycle = double.Parse(this.textBox3.Text) * 500;
            tsti = double.Parse(this.textBox4.Text) * 500;
            ttime = double.Parse(this.textBox5.Text) * 500;
            numsti = double.Parse(this.textBox6.Text);
            thsti = double.Parse(this.textBox7.Text);
            tttime = 0;
            ttcycle = 0;
            ttdead = 0;
            tnumsti = 0;
            flagsti = 0;
            x = 0; ss = 1;
            oversti = 1;
            overcycle = 0;
            allnumsti = 0;
            cyclenumsti = 0;


            stitype = this.comboBox1.SelectedIndex;
            if (stitype < 2)
            {
                BB = new double[5] { 0.00235720877285232, 0, -0.00471441754570465, 0, 0.00235720877285232 };
                AA = new double[5] { 1, -3.84341850795650, 5.55536743797448, -3.57936752958791, 0.867472133791667 };
                tdead = 50;//100ms
            }
            else
            {
                BB = new double[5] { 0.00782020803349720, 0, -0.0156404160669944, 0, 0.00782020803349720 };
                AA = new double[5] { 1, -3.34249915563035, 4.53876500523815, -2.92366104692521, 0.766006600943266 };
                tdead = 6;//12ms
            }
            buffer_in = new double[5] { 0, 0, 0, 0, 0 };
            buffer_out = new double[5] { 0, 0, 0, 0, 0 };



            if (BGW)
            {
                while (udplfp.Available > 1)
                { bytRecv1 = udplfp.Receive(ref remoteIpep); }
                backgroundWorker1.RunWorkerAsync();
                BGW = false;
            }

            this.textBox2.AppendText("开始");
            this.textBox2.AppendText(this.comboBox1.Text);
            this.textBox2.AppendText("刺激\r\n");
        }
       
        private string stimulation(double a, double b)
        {
            string ssss;

            tttime++;//总刺激时长

            ttcycle = ttcycle < tcycle ? ttcycle + 1 : 0;//刺激周期

            if (rangephase(a, b) & (ttcycle < tsti))//检测相位
            { flagsti = 1; }

            flagsti = tttime < ttime ? flagsti : 0;
            flagsti = ttcycle < tsti ? flagsti : 0;//检测周期
            flagsti = ttdead == 0 ? flagsti : 0;//不在死区

            flagsti = tnumsti < numsti ? flagsti : 0;//刺激次数内
            if (flagsti == 1)
            {
                ssss = "1";
                tnumsti = tnumsti + 1;
                sttdead = 1;//开始死区
                allnumsti++;
            }
            else
            { ssss = "0"; }


            if ((sttdead > 0) | (ttdead > 0))
            {
                ttdead = ttdead < tdead ? ttdead + 1 : 0;
                sttdead = 0;
            }


            if (ttcycle == tsti)
            {
                cyclenumsti++;
                overcycle = 1;
            }


            if (ttcycle >= tsti)
            {
                ttdead = 0;
                tnumsti = 0;
                flagsti = 0;
            }
            return (ssss);
        }
        private bool rangephase(double a, double b)
        {
            bool rp;

            if (stitype % 2 == 0)//波峰
            {
                rp = (a > -0.8) & (a < 0) & b > thsti;

            }
            else
            {
                rp = ((a < -2.7) | (a > 2.7)) & b < -thsti;
            }


            return (rp);
        }


        private double[] FHTHilbert(double[] data)
        {
            int N = data.Length;
            double[] pha = new double[N];//complex[549].Phase;
                                         // Forward operation
                                         // Copy the input to a complex array which can be processed
                                         //  in the complex domain by the FFT
            Complex[] cdata = new Complex[N];
            for (int i = 0; i < N; i++)
                cdata[i] = new Complex(data[i], 0.0);

            // Perform FFT
            FourierTransform.FFT(cdata, FourierTransform.Direction.Forward);
            TransformArray(cdata);

            // Reverse the FFT
            FourierTransform.FFT(cdata, FourierTransform.Direction.Backward);

            // Convert back to our initial double array
            for (int i = 0; i < N; i++)
                pha[i] = cdata[i].Phase;
            //data[i] = cdata[i].Imaginary;

            return (pha);

        }

        private static Complex[] TransformArray(Complex[] array)
        {
            Complex[] array1 = array;
            int N = array.Length;
            int N2 = N / 2;
            for (int i = 1; i < N2; i++)
            {
                array1[i] *= 2.0;
            }
            for (int i = N2 + 1; i < N; i++)
            {
                array1[i] = Complex.Zero;
            }
            return (array1);
        }
        private void button4_Click(object sender, RoutedEventArgs e)
        {
            //checkBox1.IsChecked = false;
            //Streamer1.ManageAxisLimits = false;//false
            //AxisLimits limits = formsPlot1.Plot.Axes.GetLimits();
            //double yMin = Math.Abs(limits.Bottom);
            //double yMax = Math.Max(yMin, limits.Top);
            //formsPlot1.Plot.Axes.SetLimitsY(-yMax / 2, yMax / 2);
        }

        private void button5_Click(object sender, RoutedEventArgs e)
        {
            //checkBox1.IsChecked = false;
            //Streamer1.ManageAxisLimits = false;//false
            //AxisLimits limits = formsPlot1.Plot.Axes.GetLimits();
            //double yMin = Math.Abs(limits.Bottom);
            //double yMax = Math.Max(yMin, limits.Top);

            //formsPlot1.Plot.Axes.SetLimitsY(-yMax * 2, yMax * 2);
        }

        private void checkBox1_CheckedChanged(object sender, EventArgs e)
        {


            //if (checkBox1.IsChecked==true)
            //{
            //    Streamer1.ManageAxisLimits = true;//false
            //}
            //else
            //{
            //    Streamer1.ManageAxisLimits = false;//false
            //}

            formsPlot1.Refresh();
        }

        

       
    }
}
