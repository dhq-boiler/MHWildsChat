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
                return isRecording ? "- ˜^‰¹’†..." : "- ‘Ò‹@’†";
            }
            return "- ‘Ò‹@’†";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
