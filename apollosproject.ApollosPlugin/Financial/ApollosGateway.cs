using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.Composition;
//using System.Globalization;
using System.Web.UI;

using Rock;
using Rock.Attribute;
using Rock.Data;
using Rock.Financial;
using Rock.Model;
using Rock.Web.Cache;
using Rock.Web.UI.Controls;

namespace apollosproject.ApollosPlugin.Financial
{

    public static class AttributeKey
    {
        public const string PromptForNameOnCard = "PromptForNameOnCard";
        public const string EnableSettlementMode = "EnableSettlementMode";
        public const string CreditCardFeeCoveragePercentage = "CreditCardFeeCoveragePercentage";
        public const string ACHTransactionFeeCoverageAmount = "ACHTransactionFeeCoverageAmount";
    }
    /// <summary>
    /// Apollos Payment Gateway
    /// </summary>
    ///

    public static class ApollosGuids
    {
        public const string ENTITYTYPE_FINANCIAL_GATEWAY_APOLLOS = "F2D0A8A3-1F95-47A2-A0FF-FF83B53AAF80";
    }

    [Description( "Apollos Payment Gateway" )]
    [Export(typeof(GatewayComponent))]
    [ExportMetadata("ComponentName", "ApollosGateway")]
    [Rock.SystemGuid.EntityTypeGuid(ApollosGuids.ENTITYTYPE_FINANCIAL_GATEWAY_APOLLOS)]

    //[BooleanField(
    //    "Prompt for Name on Card",
    //    Description = "This will tell the Gateway to prompt for the name on card.",
    //    Key = AttributeKey.PromptForNameOnCard,
    //    DefaultBooleanValue = false,
    //    Order = 5 )]

    //[DecimalField(
    //    "Credit Card Fee Coverage Percentage",
    //    Key = AttributeKey.CreditCardFeeCoveragePercentage,
    //    Description = "The credit card fee percentage that will be used to determine what to add to the person's donation, if they want to cover the fee.",
    //    IsRequired = false,
    //    DefaultValue = null,
    //    Order = 7 )]

    //[CurrencyField(
    //    "ACH Transaction Fee Coverage Amount",
    //    Key = AttributeKey.ACHTransactionFeeCoverageAmount,
    //    Description = "The  dollar amount to add to an ACH transaction, if they want to cover the fee.",
    //    IsRequired = false,
    //    DefaultValue = null,
    //    Order = 8 )]

    //[BooleanField(
    //    "Enable Settlement Mode",
    //    Key = AttributeKey.EnableSettlementMode,
    //    Description = "Makes the gateway act like a settlement gateway where it keeps all transactions in a single holding batch.",
    //    IsRequired = false,
    //    DefaultBooleanValue = false,
    //    Order = 9 )]

    public class ApollosGateway : GatewayComponent, IAutomatedGatewayComponent, IObsidianHostedGatewayComponent, IHostedGatewayComponent, IFeeCoverageGatewayComponent, ISettlementGateway, IScheduledNumberOfPaymentsGateway
    {
        /// <summary>
        /// The gateway records gifts that Apollos has already processed. It cannot take money, so
        /// every Rock-initiated payment path fails with this message instead of reporting success.
        /// </summary>
        internal const string NoPaymentProcessingMessage = "The Apollos gateway records gifts already processed by Apollos and cannot process payments. Choose your church's payment gateway instead.";

        /// <summary>
        /// Shown when someone tries to cancel an Apollos recurring gift from Rock.
        /// </summary>
        internal const string ManagedByApollosMessage = "This recurring gift is managed by Apollos. Cancel it in the Apollos app or Apollos admin to stop future charges.";

        /// <summary>
        /// Whether the schedule mirrors a Stripe subscription that Apollos manages.
        /// </summary>
        private static bool IsStripeSubscription( FinancialScheduledTransaction transaction )
        {
            return transaction?.GatewayScheduleId?.StartsWith( "sub_", StringComparison.Ordinal ) == true;
        }

        #region Obsidian

        /// <summary>
        /// Creates the customer account using a token received and returns a customer account token that can be used for future transactions.
        /// </summary>
        /// <param name="financialGateway">The financial gateway.</param>
        /// <param name="paymentInfo">The payment information.</param>
        /// <param name="errorMessage">The error message.</param>
        /// <returns></returns>
        public string CreateCustomerAccount( FinancialGateway financialGateway, ReferencePaymentInfo paymentInfo, out string errorMessage )
        {
            errorMessage = NoPaymentProcessingMessage;
            return null;
        }

        /// <summary>
        /// Gets the obsidian control file URL. This gateway has no payment entry control, so there is
        /// no URL; Rock's gateway control then shows a notice instead of any payment fields.
        /// </summary>
        /// <param name="financialGateway">The financial gateway.</param>
        /// <returns></returns>
        public string GetObsidianControlFileUrl( FinancialGateway financialGateway )
        {
            return null;
        }

        /// <inheritdoc/>
        public object GetObsidianControlSettings( FinancialGateway financialGateway, HostedPaymentInfoControlOptions options )
        {
            return new
            {
            };
        }

        /// <inheritdoc/>
        public bool TryGetPaymentTokenFromParameters( FinancialGateway financialGateway, IDictionary<string, string> parameters, out string paymentToken )
        {
            paymentToken = null;

            return false;
        }

        /// <inheritdoc/>
        public bool IsPaymentTokenCharged( FinancialGateway financialGateway, string paymentToken )
        {
            return false;
        }

        /// <inheritdoc/>
        public FinancialTransaction FetchPaymentTokenTransaction( RockContext rockContext, FinancialGateway financialGateway, int? fundId, string paymentToken )
        {
            // This method is not required in our implementation.
            throw new NotImplementedException();
        }

        #endregion Obsidian

        #region Automated Gateway Component

        /// <summary>
        /// The most recent exception thrown by the gateway's remote API
        /// </summary>
        public Exception MostRecentException { get; private set; }

        /// <summary>
        /// Handle a payment from a REST endpoint or other automated means. This payment can only be made with a saved account.
        /// </summary>
        /// <param name="financialGateway">The financial gateway.</param>
        /// <param name="paymentInfo">The payment info.</param>
        /// <param name="errorMessage">The error message.</param>
        /// <param name="metadata">Optional. Metadata key value pairs to send to the gateway</param>
        /// <returns></returns>
        public Payment AutomatedCharge( FinancialGateway financialGateway, ReferencePaymentInfo paymentInfo, out string errorMessage, Dictionary<string, string> metadata = null )
        {
            MostRecentException = null;
            errorMessage = string.Empty;
            var transaction = Charge( financialGateway, paymentInfo, out errorMessage );

            if ( !string.IsNullOrEmpty( errorMessage ) )
            {
                MostRecentException = new Exception( errorMessage );
                return null;
            }

            if ( transaction == null )
            {
                errorMessage = "No error was indicated but the transaction was null";
                MostRecentException = new Exception( errorMessage );
                return null;
            }

            return new Payment
            {
                TransactionCode = transaction.TransactionCode,
                NameOnCard = $"{paymentInfo.FirstName} {paymentInfo.LastName}",
                Amount = paymentInfo.Amount
            };
        }

        #endregion

        #region Gateway Component Implementation

        /// <summary>
        /// Gets the supported payment schedules.
        /// </summary>
        /// <value>
        /// The supported payment schedules.
        /// </value>
        public override List<DefinedValueCache> SupportedPaymentSchedules
        {
            get
            {
                var values = new List<DefinedValueCache>();
                values.Add( DefinedValueCache.Get( Rock.SystemGuid.DefinedValue.TRANSACTION_FREQUENCY_ONE_TIME ) );
                values.Add( DefinedValueCache.Get( Rock.SystemGuid.DefinedValue.TRANSACTION_FREQUENCY_WEEKLY ) );
                values.Add( DefinedValueCache.Get( Rock.SystemGuid.DefinedValue.TRANSACTION_FREQUENCY_BIWEEKLY ) );
                values.Add( DefinedValueCache.Get( Rock.SystemGuid.DefinedValue.TRANSACTION_FREQUENCY_FIRST_AND_FIFTEENTH ) );
                values.Add( DefinedValueCache.Get( Rock.SystemGuid.DefinedValue.TRANSACTION_FREQUENCY_TWICEMONTHLY ) );
                values.Add( DefinedValueCache.Get( Rock.SystemGuid.DefinedValue.TRANSACTION_FREQUENCY_MONTHLY ) );
                return values;
            }
        }

        /// <summary>
        /// Gets the URL that the Gateway Information UI will navigate to when they click the 'Configure' link
        /// </summary>
        /// <value>The configure URL.</value>
        public string ConfigureURL => "";

        /// <summary>
        /// Gets the URL that the Gateway Information UI will navigate to when they click the 'Learn More' link
        /// </summary>
        /// <value>The learn more URL.</value>
        public string LearnMoreURL => "";

        /// <summary>
        /// Gets a value indicating whether the gateway requires the name on card for CC processing
        /// </summary>
        /// <param name="financialGateway">The financial gateway.</param>
        /// <returns></returns>
        /// <value>
        ///   <c>true</c> if [name on card required]; otherwise, <c>false</c>.
        /// </value>
        public override bool PromptForNameOnCard( FinancialGateway financialGateway )
        {
            return GetAttributeValue( financialGateway, AttributeKey.PromptForNameOnCard ).AsBoolean();
        }

        /// <summary>
        /// Gets a value indicating whether [address required].
        /// </summary>
        /// <param name="financialGateway">The financial gateway.</param>
        /// <returns></returns>
        /// <value>
        ///   <c>true</c> if [address required]; otherwise, <c>false</c>.
        /// </value>
        public override bool PromptForBillingAddress( FinancialGateway financialGateway )
        {
            return true;
        }

        /// <summary>
        /// This gateway never collects payment details, so Rock must not show its own card or bank fields for it.
        /// </summary>
        public override bool SupportsStandardRockPaymentEntryForm => false;

        /// <summary>
        /// The payment method of a schedule can't be changed from Rock; schedules are managed in Apollos.
        /// </summary>
        public override bool IsUpdatingSchedulePaymentMethodSupported => false;

        /// <summary>
        /// Charges the specified payment info.
        /// </summary>
        /// <param name="financialGateway">The financial gateway.</param>
        /// <param name="paymentInfo">The payment info.</param>
        /// <param name="errorMessage">The error message.</param>
        /// <returns></returns>
        public override FinancialTransaction Charge( FinancialGateway financialGateway, PaymentInfo paymentInfo, out string errorMessage )
        {
            errorMessage = NoPaymentProcessingMessage;
            return null;
        }

        /// <summary>
        /// Authorizes the specified payment information.
        /// </summary>
        /// <param name="financialGateway">The financial gateway.</param>
        /// <param name="paymentInfo">The payment information.</param>
        /// <param name="errorMessage">The error message.</param>
        /// <returns></returns>
        public override FinancialTransaction Authorize( FinancialGateway financialGateway, PaymentInfo paymentInfo, out string errorMessage )
        {
            errorMessage = NoPaymentProcessingMessage;
            return null;
        }
        /// <summary>
        /// Credits the specified transaction.
        /// </summary>
        /// <param name="transaction">The transaction.</param>
        /// <param name="amount">The amount.</param>
        /// <param name="comment">The comment.</param>
        /// <param name="errorMessage">The error message.</param>
        /// <returns></returns>
        public override FinancialTransaction Credit( FinancialTransaction transaction, decimal amount, string comment, out string errorMessage )
        {
            errorMessage = NoPaymentProcessingMessage;
            return null;
        }

        /// <summary>
        /// Adds the scheduled payment.
        /// </summary>
        /// <param name="financialGateway">The financial gateway.</param>
        /// <param name="schedule">The schedule.</param>
        /// <param name="paymentInfo">The payment info.</param>
        /// <param name="errorMessage">The error message.</param>
        /// <returns></returns>
        public override FinancialScheduledTransaction AddScheduledPayment( FinancialGateway financialGateway, PaymentSchedule schedule, PaymentInfo paymentInfo, out string errorMessage )
        {
            errorMessage = NoPaymentProcessingMessage;
            return null;
        }

        /// <summary>
        /// Reactivates the scheduled payment.
        /// </summary>
        /// <param name="transaction">The transaction.</param>
        /// <param name="errorMessage">The error message.</param>
        /// <returns></returns>
        public override bool ReactivateScheduledPayment( FinancialScheduledTransaction transaction, out string errorMessage )
        {
            errorMessage = NoPaymentProcessingMessage;
            return false;
        }

        /// <summary>
        /// Updates the scheduled payment.
        /// </summary>
        /// <param name="transaction">The transaction.</param>
        /// <param name="paymentInfo">The payment info.</param>
        /// <param name="errorMessage">The error message.</param>
        /// <returns></returns>
        public override bool UpdateScheduledPayment( FinancialScheduledTransaction transaction, PaymentInfo paymentInfo, out string errorMessage )
        {
            errorMessage = NoPaymentProcessingMessage;
            return false;
        }

        /// <summary>
        /// Cancels the scheduled payment.
        /// </summary>
        /// <param name="transaction">The transaction.</param>
        /// <param name="errorMessage">The error message.</param>
        /// <returns></returns>
        public override bool CancelScheduledPayment( FinancialScheduledTransaction transaction, out string errorMessage )
        {
            // Apollos recurring gifts live in Stripe. Marking one inactive here would leave Stripe
            // charging the donor, so refuse and send them to Apollos. Schedules that never came
            // from Stripe can still be cleaned up locally.
            if ( IsStripeSubscription( transaction ) )
            {
                errorMessage = ManagedByApollosMessage;
                return false;
            }

            transaction.IsActive = false;
            errorMessage = string.Empty;
            return true;
        }

        /// <summary>
        /// Gets the scheduled payment status.
        /// </summary>
        /// <param name="transaction">The transaction.</param>
        /// <param name="errorMessage">The error message.</param>
        /// <returns></returns>
        public override bool GetScheduledPaymentStatus( FinancialScheduledTransaction transaction, out string errorMessage )
        {
            transaction.LastStatusUpdateDateTime = RockDateTime.Now;
            if ( !transaction.IsActive )
            {
                transaction.NextPaymentDate = null;
                transaction.Status = FinancialScheduledTransactionStatus.Canceled;
            }

            errorMessage = string.Empty;
            return true;
        }

        /// <summary>
        /// Gets the payments that have been processed for any scheduled transactions
        /// </summary>
        /// <param name="financialGateway">The financial gateway.</param>
        /// <param name="startDate">The start date.</param>
        /// <param name="endDate">The end date.</param>
        /// <param name="errorMessage">The error message.</param>
        /// <returns></returns>
        public override List<Payment> GetPayments( FinancialGateway financialGateway, DateTime startDate, DateTime endDate, out string errorMessage )
        {
            // Gifts reach Rock through the Apollos finance sync, not through Rock's payment download.
            errorMessage = string.Empty;
            return new List<Payment>();
        }

        /// <summary>
        /// Gets an optional reference identifier needed to process future transaction from saved account.
        /// </summary>
        /// <param name="transaction">The transaction.</param>
        /// <param name="errorMessage">The error message.</param>
        /// <returns></returns>
        public override string GetReferenceNumber( FinancialTransaction transaction, out string errorMessage )
        {
            errorMessage = string.Empty;
            return transaction.TransactionCode;
        }

        /// <summary>
        /// Gets an optional reference identifier needed to process future transaction from saved account.
        /// </summary>
        /// <param name="scheduledTransaction">The scheduled transaction.</param>
        /// <param name="errorMessage">The error message.</param>
        /// <returns></returns>
        public override string GetReferenceNumber( FinancialScheduledTransaction scheduledTransaction, out string errorMessage )
        {
            errorMessage = string.Empty;
            return string.Empty;
        }

        /// <summary>
        /// Gets the next payment date.
        /// </summary>
        /// <param name="scheduledTransaction">The transaction.</param>
        /// <param name="lastTransactionDate">The last transaction date.</param>
        /// <returns></returns>
        public override DateTime? GetNextPaymentDate( FinancialScheduledTransaction scheduledTransaction, DateTime? lastTransactionDate )
        {
            if ( scheduledTransaction.IsActive )
            {
                return CalculateNextPaymentDate( scheduledTransaction, lastTransactionDate );
            }
            else
            {
                return scheduledTransaction.NextPaymentDate;
            }
        }

        /// <inheritdoc/>
        public override List<DateTime> GetScheduledPaymentDates( int scheduledTransactionFrequencyValueId, DateTime startDate, int numberOfPayments )
        {
            if ( numberOfPayments < 1 )
            {
                return new List<DateTime>();
            }

            // Get the DV from cache
            var dv = DefinedValueCache.Get( scheduledTransactionFrequencyValueId );
            if ( dv == null )
            {
                return new List<DateTime>(); // unknown frequency
            }

            // GUID string for switch matching
            var frequency = dv.Guid.ToString().ToUpperInvariant();

            var paymentDates = new List<DateTime>( numberOfPayments );

            switch ( frequency )
            {
                case Rock.SystemGuid.DefinedValue.TRANSACTION_FREQUENCY_BIWEEKLY:
                    for ( var i = 0; i < numberOfPayments; i++ )
                    {
                        paymentDates.Add( startDate.AddDays( i * 14 ) );
                    }
                    return paymentDates;

                case Rock.SystemGuid.DefinedValue.TRANSACTION_FREQUENCY_TWICEMONTHLY:
                case Rock.SystemGuid.DefinedValue.TRANSACTION_FREQUENCY_FIRST_AND_FIFTEENTH:

                    DateTime GetNext1st( DateTime dt )
                    {
                        dt = dt.AddMonths( 1 );
                        return dt.Day == 1 ? dt : dt.AddDays( 1 - dt.Day );
                    }

                    DateTime GetNext15th( DateTime dt )
                    {
                        if ( dt.Day >= 15 )
                        {
                            dt = dt.AddMonths( 1 );
                        }
                        return dt.Day == 15 ? dt : dt.AddDays( 15 - dt.Day );
                    }

                    // Normalize starting date to 1 or 15
                    if ( startDate.Day > 15 )
                    {
                        startDate = GetNext1st( startDate );
                    }
                    else if ( startDate.Day > 1 && startDate.Day < 15 )
                    {
                        startDate = GetNext15th( startDate );
                    }

                    for ( var i = 0; i < numberOfPayments; i++ )
                    {
                        paymentDates.Add( startDate );
                        startDate = startDate.Day == 1 ? GetNext15th( startDate ) : GetNext1st( startDate );
                    }

                    return paymentDates;

                case Rock.SystemGuid.DefinedValue.TRANSACTION_FREQUENCY_MONTHLY:
                    for ( var i = 0; i < numberOfPayments; i++ )
                    {
                        paymentDates.Add( startDate.AddMonths( i ) );
                    }
                    return paymentDates;

                case Rock.SystemGuid.DefinedValue.TRANSACTION_FREQUENCY_ONE_TIME:
                    return new List<DateTime> { startDate };

                case Rock.SystemGuid.DefinedValue.TRANSACTION_FREQUENCY_QUARTERLY:
                    for ( var i = 0; i < numberOfPayments; i++ )
                    {
                        paymentDates.Add( startDate.AddMonths( i * 3 ) );
                    }
                    return paymentDates;

                case Rock.SystemGuid.DefinedValue.TRANSACTION_FREQUENCY_TWICEYEARLY:
                    for ( var i = 0; i < numberOfPayments; i++ )
                    {
                        paymentDates.Add( startDate.AddMonths( i * 6 ) );
                    }
                    return paymentDates;

                case Rock.SystemGuid.DefinedValue.TRANSACTION_FREQUENCY_WEEKLY:
                    for ( var i = 0; i < numberOfPayments; i++ )
                    {
                        paymentDates.Add( startDate.AddDays( i * 7 ) );
                    }
                    return paymentDates;

                case Rock.SystemGuid.DefinedValue.TRANSACTION_FREQUENCY_YEARLY:
                    for ( var i = 0; i < numberOfPayments; i++ )
                    {
                        paymentDates.Add( startDate.AddYears( i ) );
                    }
                    return paymentDates;

                default:
                    return new List<DateTime>();
            }
        }


        #endregion

        #region IHostedGatewayComponent

        /// <summary>
        /// Gets the hosted payment information control which will be used to collect CreditCard, ACH fields
        /// Note: A HostedPaymentInfoControl can optionally implement <seealso cref="IHostedGatewayPaymentControlTokenEvent" />
        /// </summary>
        /// <param name="financialGateway">The financial gateway.</param>
        /// <param name="controlId">The control identifier.</param>
        /// <param name="options">The options.</param>
        /// <returns>Control.</returns>
        public Control GetHostedPaymentInfoControl( FinancialGateway financialGateway, string controlId, HostedPaymentInfoControlOptions options )
        {
            // This gateway never collects payment details, so the control only explains that.
            return new NotificationBox
            {
                ID = controlId,
                NotificationBoxType = NotificationBoxType.Warning,
                Text = NoPaymentProcessingMessage
            };
        }

        /// <summary>
        /// Gets the JavaScript needed to tell the hostedPaymentInfoControl to get send the paymentInfo and get a token.
        /// Have your 'Next' or 'Submit' call this so that the hostedPaymentInfoControl will fetch the token/response
        /// </summary>
        /// <param name="financialGateway">The financial gateway.</param>
        /// <param name="hostedPaymentInfoControl">The hosted payment information control.</param>
        /// <returns>System.String.</returns>
        public string GetHostPaymentInfoSubmitScript( FinancialGateway financialGateway, Control hostedPaymentInfoControl )
        {
            // There is no payment control to submit.
            return string.Empty;
        }

        /// <summary>
        /// Populates the properties of the referencePaymentInfo from this gateway's <seealso cref="M:Rock.Financial.IHostedGatewayComponent.GetHostedPaymentInfoControl(Rock.Model.FinancialGateway,System.String)">hostedPaymentInfoControl</seealso>
        /// This includes the ReferenceNumber, plus any other fields that the gateway wants to set
        /// </summary>
        /// <param name="financialGateway">The financial gateway.</param>
        /// <param name="hostedPaymentInfoControl">The hosted payment information control.</param>
        /// <param name="referencePaymentInfo">The reference payment information.</param>
        /// <param name="errorMessage">The error message.</param>
        public void UpdatePaymentInfoFromPaymentControl( FinancialGateway financialGateway, Control hostedPaymentInfoControl, ReferencePaymentInfo referencePaymentInfo, out string errorMessage )
        {
            // No payment token or customer identifier is ever issued by this gateway.
            errorMessage = NoPaymentProcessingMessage;
        }

        /// <summary>
        /// Gets the earliest scheduled start date that the gateway will accept for the start date, based on the current local time.
        /// </summary>
        /// <param name="financialGateway">The financial gateway.</param>
        /// <returns>DateTime.</returns>
        public DateTime GetEarliestScheduledStartDate( FinancialGateway financialGateway )
        {
            return RockDateTime.Today.AddDays( 1 ).Date;
        }

        /// <summary>
        /// Gets the hosted gateway modes that this gateway has configured/supports. Use this to determine which mode to use (in cases where both are supported, like Scheduled Payments lists ).
        /// If the Gateway supports both hosted and unhosted (and has Hosted mode configured), hosted mode should be preferred.
        /// </summary>
        /// <param name="financialGateway">The financial gateway.</param>
        /// <returns>HostedGatewayMode[].</returns>
        /// <value>
        /// The hosted gateway modes that this gateway supports
        /// </value>
        public HostedGatewayMode[] GetSupportedHostedGatewayModes( FinancialGateway financialGateway )
        {
            // No mode: Rock then never offers to take a payment through this gateway. Rock's own card
            // fields stay hidden through SupportsStandardRockPaymentEntryForm and
            // IsUpdatingSchedulePaymentMethodSupported.
            return new HostedGatewayMode[0];
        }

        #endregion IHostedGatewayComponent

        #region IFeeCoverageGatewayComponent

        /// <inheritdoc/>
        public decimal? GetCreditCardFeeCoveragePercentage( FinancialGateway financialGateway )
        {
            return this.GetAttributeValue( financialGateway, AttributeKey.CreditCardFeeCoveragePercentage )?.AsDecimalOrNull();
        }

        /// <inheritdoc/>
        public decimal? GetACHFeeCoverageAmount( FinancialGateway financialGateway )
        {
            return this.GetAttributeValue( financialGateway, AttributeKey.ACHTransactionFeeCoverageAmount )?.AsDecimalOrNull();
        }

        #endregion IFeeCoverageGatewayComponent

        #region ISettlementGateway

        private static readonly Guid SettlementBatchGuid = new Guid( "3cf3913f-20cd-4d34-8af6-4af54c85fe4a" );

        /// <inheritdoc/>
        public int? GetSettlementBatchId( FinancialGateway financialGateway, FinancialTransaction financialTransaction )
        {
            if ( !GetAttributeValue( financialGateway, AttributeKey.EnableSettlementMode ).AsBoolean() )
            {
                return null;
            }

            using ( var rockContext = new RockContext() )
            {
                var batchService = new FinancialBatchService( rockContext );
                var batchId = batchService.GetId( SettlementBatchGuid );

                if ( batchId.HasValue )
                {
                    return batchId;
                }

                var batch = new FinancialBatch
                {
                    Name = "Apollos Gateway Settlement",
                    BatchStartDateTime = RockDateTime.Now,
                    Status = BatchStatus.Open,
                    Guid = SettlementBatchGuid,
                    IsAutomated = true
                };

                batchService.Add( batch );

                var batchChanges = new History.HistoryChangeList();
                FinancialBatchService.EvaluateNewBatchHistory( batch, batchChanges );

                rockContext.SaveChanges();

                // Save the changes history for the batch
                HistoryService.SaveChanges(
                    rockContext,
                    typeof( FinancialBatch ),
                    Rock.SystemGuid.Category.HISTORY_FINANCIAL_BATCH.AsGuid(),
                    batch.Id,
                    batchChanges
                );

                return batch.Id;
            }
        }

        #endregion
    }
}
