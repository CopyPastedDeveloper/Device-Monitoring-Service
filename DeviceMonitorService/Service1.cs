using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Net.NetworkInformation;
using System.ServiceProcess;
using System.Threading;
using System.Diagnostics;
using System.IO;

namespace DeviceMonitorService
{
    public partial class DeviceMonitorService : ServiceBase
    {
        private Timer _timer;
        private string _connectionString = "Server=DESKTOP-QRMV3JV\\SQLEXPRESS;Database=DeviceMonitoringDB;User Id=dtradmin;Password=dtradmin;Trusted_Connection=True;";

        public DeviceMonitorService()
        {
            InitializeComponent();
        }

        protected override void OnStart(string[] args)
        {
            _timer = new Timer(CheckDevices, null, 0, 5000); // Every 5 seconds
        }

        protected override void OnStop()
        {
            _timer?.Dispose();
        }

        //private void CheckDevices(object state)
        //{
        //    try
        //    {
        //        var devices = GetDevicesFromDb();

        //        foreach (var device in devices)
        //        {
        //            bool isOnline = PingDevice(device.IPAddress);
        //            LogDeviceStatus(device.Id, isOnline);
        //        }
        //    }
        //    catch (Exception ex)
        //    {
        //        // Optional: Log to file or event viewer
        //    }
        //}
        private void CheckDevices(object state)
        {
            try
            {
                File.AppendAllText(@"C:\Temp\DeviceMonitor.log", $"[{DateTime.Now}] Tick\r\n");

                var devices = GetDevicesFromDb();
                File.AppendAllText(@"C:\Temp\DeviceMonitor.log", $"Loaded {devices.Count} devices\r\n");

                foreach (var device in devices)
                {
                    bool isOnline = PingDevice(device.IPAddress);
                    File.AppendAllText(@"C:\Temp\DeviceMonitor.log", $"Pinged {device.IPAddress}: {(isOnline ? "Online" : "Offline")}\r\n");

                    LogDeviceStatus(device.Id, isOnline);
                    File.AppendAllText(@"C:\Temp\DeviceMonitor.log", $"Logged status to DB\r\n");
                }
            }
            catch (Exception ex)
            {
                File.AppendAllText(@"C:\Temp\DeviceMonitor.log", $"ERROR: {ex.Message}\r\n");
            }
        }



        private List<DeviceModel> GetDevicesFromDb()
        {
            var devices = new List<DeviceModel>();

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                conn.Open();
                SqlCommand cmd = new SqlCommand("SELECT Id, IPAddress FROM Devices", conn);
                SqlDataReader reader = cmd.ExecuteReader();

                while (reader.Read())
                {
                    devices.Add(new DeviceModel
                    {
                        Id = reader.GetInt32(0),
                        IPAddress = reader.GetString(1)
                    });
                }
            }

            return devices;
        }

        private bool PingDevice(string ipAddress)
        {
            try
            {
                Ping ping = new Ping();
                PingReply reply = ping.Send(ipAddress, 1000);
                return reply.Status == IPStatus.Success;
            }
            catch
            {
                return false;
            }
        }

        //private void LogDeviceStatus(int deviceId, bool isOnline)
        //{
        //    using (SqlConnection conn = new SqlConnection(_connectionString))
        //    {
        //        conn.Open();
        //        SqlCommand cmd = new SqlCommand("INSERT INTO DeviceStatus (DeviceId, IsOnline) VALUES (@DeviceId, @IsOnline)", conn);
        //        cmd.Parameters.AddWithValue("@DeviceId", deviceId);
        //        cmd.Parameters.AddWithValue("@IsOnline", isOnline);
        //        cmd.ExecuteNonQuery();
        //    }
        //}

        private void LogDeviceStatus(int deviceId, bool isOnline)
        {
            float cpu = GetCpuUsage();
            float ram = GetAvailableRAM();
            float disk = GetDiskUsage();

            using (SqlConnection conn = new SqlConnection(_connectionString))
            {
                conn.Open();
                SqlCommand cmd = new SqlCommand("INSERT INTO DeviceStatus (DeviceId, IsOnline, CpuUsage, RamUsage, DiskUsage) VALUES (@DeviceId, @IsOnline, @Cpu, @Ram, @Disk)", conn);
                cmd.Parameters.AddWithValue("@DeviceId", deviceId);
                cmd.Parameters.AddWithValue("@IsOnline", isOnline);
                cmd.Parameters.AddWithValue("@Cpu", cpu);
                cmd.Parameters.AddWithValue("@Ram", ram);
                cmd.Parameters.AddWithValue("@Disk", disk);
                cmd.ExecuteNonQuery();
            }
        }


        private float GetCpuUsage()
        {
            using (PerformanceCounter cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total"))
            {
                cpuCounter.NextValue();
                Thread.Sleep(1000); // Required for accurate CPU reading
                return cpuCounter.NextValue();
            }
        }

        private float GetAvailableRAM()
        {
            using (PerformanceCounter ramCounter = new PerformanceCounter("Memory", "Available MBytes"))
            {
                return ramCounter.NextValue();
            }
        }

        private float GetDiskUsage()
        {
            float totalUsage = 0;
            int driveCount = 0;

            foreach (DriveInfo drive in DriveInfo.GetDrives())
            {
                if (drive.IsReady && drive.DriveType == DriveType.Fixed)
                {
                    long used = drive.TotalSize - drive.TotalFreeSpace;
                    totalUsage += ((float)used / drive.TotalSize);
                    driveCount++;
                }
            }

            return driveCount > 0 ? (totalUsage / driveCount) * 100 : 0;
        }






    }

    public class DeviceModel
    {
        public int Id { get; set; }
        public string IPAddress { get; set; }
    }
}
