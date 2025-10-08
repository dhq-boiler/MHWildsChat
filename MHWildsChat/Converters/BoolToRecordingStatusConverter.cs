using System;
using System.Globalization;
using System.Windows.Data;

namespace MHWildsChat
{
    public class BoolToRecordingStatusConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool isRecording)
            {
                return isRecording ? "- Recording..." : "- Standby";
            }
            return "- Standby";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
