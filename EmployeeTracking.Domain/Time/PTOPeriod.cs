namespace EmployeeTracking.Domain.Time
{
    /// <summary>
    /// PTO years follow the employee's hire anniversary, not the calendar year.
    /// The period that starts on the anniversary in year Y is stored as Year = Y.
    /// </summary>
    public static class PTOPeriod
    {
        public static DateOnly AnniversaryInYear(DateOnly hireDate, int year)
        {
            var day = Math.Min(hireDate.Day, DateTime.DaysInMonth(year, hireDate.Month));
            return new DateOnly(year, hireDate.Month, day);
        }

        public static int YearFor(DateOnly hireDate, DateOnly asOf)
        {
            var anniversary = AnniversaryInYear(hireDate, asOf.Year);
            return asOf >= anniversary ? asOf.Year : asOf.Year - 1;
        }

        public static DateOnly Start(DateOnly hireDate, DateOnly asOf)
            => AnniversaryInYear(hireDate, YearFor(hireDate, asOf));

        public static DateOnly End(DateOnly hireDate, DateOnly asOf)
            => AnniversaryInYear(hireDate, YearFor(hireDate, asOf) + 1).AddDays(-1);
    }
}
