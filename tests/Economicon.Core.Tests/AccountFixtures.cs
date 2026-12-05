// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core.Tests;

/// <summary>
/// One small type four times: as first written, then with a public member added, removed and changed. The
/// copies share a name so that their member lines differ only where the member does.
/// </summary>
public static class AccountFixtures
{
    public static class Original
    {
        public class Account
        {
            private int _balance;

            public int Balance => _balance;

            public void Deposit(int amount) => _balance += amount;

            protected void Close() => _balance = 0;

            protected internal void Reopen() => _balance = 1;

            internal void Audit() => _balance = 2;

            private protected void Freeze() => _balance = 3;
        }
    }

    public static class WithAddedMember
    {
        public class Account
        {
            private int _balance;

            public int Balance => _balance;

            public void Deposit(int amount) => _balance += amount;

            public void Withdraw(int amount) => _balance -= amount;

            protected void Close() => _balance = 0;

            protected internal void Reopen() => _balance = 1;

            internal void Audit() => _balance = 2;

            private protected void Freeze() => _balance = 3;
        }
    }

    public static class WithRemovedMember
    {
        public class Account
        {
            private int _balance;

            public int Balance => _balance;

            protected void Close() => _balance = 0;

            protected internal void Reopen() => _balance = 1;

            internal void Audit() => _balance = 2;

            private protected void Freeze() => _balance = 3;
        }
    }

    public static class WithChangedMember
    {
        public class Account
        {
            private long _balance;

            public int Balance => (int)_balance;

            public void Deposit(long amount) => _balance += amount;

            protected void Close() => _balance = 0;

            protected internal void Reopen() => _balance = 1;

            internal void Audit() => _balance = 2;

            private protected void Freeze() => _balance = 3;
        }
    }
}
