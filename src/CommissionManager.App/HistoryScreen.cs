using System.Windows;
using System.Windows.Controls;
using CommissionManager.Application;
using CommissionManager.Domain;

namespace CommissionManager.App;

public partial class MainWindow
{
    private long historySellerId;
    private string historySearch = "";

    private async Task<UIElement> History()
    {
        var sellers = await vm.Store.Sellers();
        var periods = await vm.Store.Periods(historySellerId == 0 ? null : historySellerId);
        var root = Stack();
        var filter = Entry(EditionText.Get("SearchCampaign"), historySearch, false);
        var seller = Choice(sellers.Select(x => x.Id).Prepend(0), id => id == 0 ? EditionText.Get("AllSellers") :
            $"{sellers.Single(x => x.Id == id).Name} · {sellers.Single(x => x.Id == id).Code}", historySellerId);
        var visibilityYears = periods.Select(p => p.Year).Distinct().OrderByDescending(x => x).Prepend(0).ToArray();
        var year = Choice(visibilityYears, y => y == 0 ? EditionText.Get("AllYears") : YearLabel(y), 0);
        var month = Choice(Enumerable.Range(0, 13), m => m == 0 ? EditionText.Get("AllMonths") : EditionDates.Months[m - 1], 0);
        root.Children.Add(Toolbar(Field(EditionText.Get("Campaign"), filter), Field(EditionText.Get("Year"), year), Field(EditionText.Get("Month"), month), Field(EditionText.Get("Seller"), seller),
            Action(EditionText.Get("ApplySellerFilter"), async () =>
            {
                historySellerId = Selected<long>(seller);
                await Navigate(Screen.History, false);
            }, true)));

        if (periods.Count == 0)
            root.Children.Add(Secondary(EditionText.Get("NoPeriodsMatchTheseFilters")));
        var tree = new TreeView { Height = 266 };
        void Filter()
        {
            historySearch = filter.Text;
            string key = SellerValidator.Key(historySearch);
            int selectedYear = year.SelectedValue is int y ? y : 0;
            int selectedMonth = month.SelectedValue is int m ? m : 0;
            tree.Items.Clear();
            foreach (var groupedYear in periods.Where(x => SellerValidator.Key(x.Campaign).Contains(key, StringComparison.Ordinal)
                && (selectedYear == 0 || x.Year == selectedYear) && (selectedMonth == 0 || x.Month == selectedMonth)).GroupBy(x => x.Year))
            {
                var yearItem = new TreeViewItem { Header = YearLabel(groupedYear.Key), IsExpanded = true };
                foreach (var groupedMonth in groupedYear.GroupBy(x => x.Month))
                {
                    var monthItem = new TreeViewItem { Header = EditionDates.Months[groupedMonth.Key - 1], IsExpanded = true };
                    foreach (var p in groupedMonth)
                        monthItem.Items.Add(new TreeViewItem { Header = $"{p.Campaign}{EditionText.Get("Version")}{Num(p.Revision)} · {State(p)}", Tag = p.Id });
                    yearItem.Items.Add(monthItem);
                }
                tree.Items.Add(yearItem);
            }
        }
        Filter();
        filter.TextChanged += (_, _) => Filter();
        year.SelectionChanged += (_, _) => Filter();
        month.SelectionChanged += (_, _) => Filter();
        root.Children.Add(Surface(tree, new Thickness(0)));
        root.Children.Add(Toolbar(Action(EditionText.Get("OpenPeriod"), () => Open(Screen.Periods)), Action(EditionText.Get("SellerReportAndExcelExport"), () => Open(Screen.SellerReport), true),
            Action(EditionText.Get("SupervisorReport"), () => Open(Screen.Supervisor))));

        if (historySellerId != 0)
        {
            var comparison = (await vm.Store.CompareSeller(historySellerId)).Select(x => new Comparison(x)).ToArray();
            var table = Table(comparison, (EditionText.Get("Period"), "Period"), (EditionText.Get("RecordedName"), "Name"), (EditionText.Get("Status"), "Status"), (EditionText.Get("Sales"), "Sales"), (EditionText.Get("FinalBenefits"), "Benefits"));
            table.Height = 190;
            root.Children.Add(Text(EditionText.Get("SellerPerformanceComparison_18a12707"), 16, true));
            root.Children.Add(Surface(table, new Thickness(0)));
        }

        var audit = (await vm.Store.AuditTrail()).Select(x => new LogRow(x)).ToArray();
        if (audit.Length > 0)
        {
            var table = Table(audit, (EditionText.Get("Time"), "Time"), (EditionText.Get("Action"), "Operation"), (EditionText.Get("Record"), "Subject"), (EditionText.Get("Details"), "Detail"));
            table.Height = 220;
            var expander = new Expander { Header = EditionText.Get("RecentAuditActivity"), Content = table, Margin = new Thickness(0, 6, 0, 0) };
            root.Children.Add(expander);
        }
        return Scroller(root);

        async Task Open(Screen screen)
        {
            if (tree.SelectedItem is not TreeViewItem { Tag: long selected })
                throw new BusinessException(EditionText.Get("SelectAPeriodInHistory"));
            periodId = selected;
            participantId = 0;
            newPeriod = false;
            performanceEdit = false;
            await Navigate(screen, false);
        }
    }

    private sealed record Comparison(HistorySummary Model)
    {
        public string Period => EditionDates.Period(Model.Period);
        public string Name => Model.Name;
        public string Status => State(Model.Period);
#if INTERNATIONAL_EDITION
        public string Sales => Money(Model.Period.Currency, Model.Sales, true);
        public string Benefits => Money(Model.Period.Currency, Model.Benefits, true);
#else
        public string Sales => Num(Model.Sales);
        public string Benefits => Num(Model.Benefits);
#endif
    }
    private sealed record LogRow(AuditEntry Model)
    {
        private DateTime Timestamp => Model.At.LocalDateTime;
        public string Time => $"{EditionDates.Date(DateOnly.FromDateTime(Timestamp))} {EditionDates.Digits(Timestamp.ToString("HH:mm"))}";
        public string Operation => Model.Operation;
        public string Subject => Model.Subject;
        public string Detail => Model.Detail;
    }
}
