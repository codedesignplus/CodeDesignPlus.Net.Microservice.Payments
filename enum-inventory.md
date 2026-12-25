# Inventario de enums

Una fila por cada `public enum` de este repositorio. El CI falla si un enum del código no tiene fila, o si una fila ya no
corresponde a ningún enum (`enum-inventory-guardrails.py`, en `codedesignplus/workflows`).

Antes de añadir una fila, el enum pasa tres pruebas. Si cumple una sola, no es un enum: es un catálogo, y se siembra.

1. Nada se bifurca sobre él.
2. La lista no es nuestra: la decide la ley, un país o un estándar.
3. Alguien de fuera del equipo podría necesitar añadir un valor.

Si sobrevive a las tres, la justificación nombra **la bifurcación concreta** que habría que escribir para añadir un valor.
Las filas `sin clasificar` son anteriores a esta regla y se revisan al trabajar en su módulo; una fila nueva no nace así.

| Enum | Solución | Clasificación | Justificación |
|---|---|---|---|
| AccountType | CodeDesignPlus.Net.Microservice.Payments | sin clasificar | — |
| CommissionType | CodeDesignPlus.Net.Microservice.Payments | sin clasificar | — |
| DisbursementRejection | CodeDesignPlus.Net.Microservice.Payments | enum | respuesta cerrada del RPC `RequestDisbursement`: quien llama bifurca por ella para saber si repetir el pedido puede salir bien (`NoBeneficiary` se vuelve a pedir al registrarse la cuenta; `InvalidRequest` no). `PaymentService.RequestDisbursement` la traduce a la del proto y `RequestDisbursementCommandHandler` de ms-invoicing elige por ella entre esperar al beneficiario y rechazar. El texto sale del catalogo de errores, en cuatro idiomas (pendings/802) |
| DisbursementStatus | CodeDesignPlus.Net.Microservice.Payments | sin clasificar | — |
| GatewayCredentialGroup | CodeDesignPlus.Net.Microservice.Payments | enum | `MerchantAccountConnector` valida y sella cada grupo por separado: Collect al conectar la cuenta (`ValidateCollectAsync`) y Payouts al conectar los pagos a terceros (`ValidatePayoutsAsync`, que además pide la cuenta de origen); un grupo nuevo exige su comando y su lugar en `MerchantAccountAggregate` (pendings/660) |
| MerchantAccountEnvironment | CodeDesignPlus.Net.Microservice.Payments | enum | `MerchantAccountConnector` rechaza las llaves de un ambiente distinto al del despliegue y `WompiClient` elige la URL base del proveedor por él; un tercer ambiente exigiría su URL y su prefijo de llave en el adaptador (pendings/660) |
| MerchantAccountStatus | CodeDesignPlus.Net.Microservice.Payments | enum | máquina de estado de la cuenta de recaudo: `MerchantAccountAggregate.Connect` (desde PendingConnection o Disabled), `ReplaceKeys` y `Disconnect` (desde Active o Invalid); `MerchantCredentialsResolver` solo cobra con Active (pendings/660) |
| NextActionType | CodeDesignPlus.Net.Microservice.Payments | sin clasificar | — |
| PaymentFailureReason | CodeDesignPlus.Net.Microservice.Payments | enum | por qué no se completó un cobro, sin nombres del proveedor: cada adaptador traduce sus estados (`WompiProvider.FailureReasonOf`: DECLINED, VOIDED, ERROR) y `PaymentAggregate.ReasonFor` fija `Expired` cuando la sesión vence y `None` cuando se aprueba; la pantalla del pagador elige el texto por valor (`GET Payment/{id}/outcome`). Un motivo nuevo exige su traducción en cada adaptador y su texto en la pantalla (pendings/622) |
| PaymentGatewayCapability | CodeDesignPlus.Net.Microservice.Payments | enum | `PaymentProviderFactory.CapabilitiesOf` la deduce de las interfaces que implementa cada adaptador (ICollectProvider, ISettlementProvider, IPayoutProvider, IRefundProvider) y `PaymentGatewayCountryTermsReader` rechaza tarifas de pagos a terceros sin Payouts; una capacidad nueva exige su interfaz (pendings/660, 792) |
| PaymentStatus | CodeDesignPlus.Net.Microservice.Payments | sin clasificar | — |
| PayoutPurpose | CodeDesignPlus.Net.Microservice.Payments | enum | viene del contrato gRPC del SDK (etapa 1 del 660); hoy nada se bifurca sobre él: la etapa 7 debe decidir con él el `paymentType` del lote del proveedor y que un Withdrawal solo vaya a la cuenta de la propia copropiedad, o pasar a catálogo |
| PayoutRejection | CodeDesignPlus.Net.Microservice.Payments | enum | por qué la pasarela no puede pagar ahora: `PayoutQuoter.QuoteAsync` y `RequestPayoutCommandHandler` lo responden sin crear nada y el gRPC lo traduce a `PAYOUT_REJECTION_*`; quien llama se bifurca por valor (ms-expenses, `ExpenseGatewayPayout`, elige su error: el saldo se recarga y se repite, los pagos a terceros sin conectar no). Un motivo nuevo exige su valor en el `.proto` del SDK y la rama de cada llamador (pendings/660) |
| PayoutSourceAccountStatus | CodeDesignPlus.Net.Microservice.Payments | enum | traducción propia de los estados de cada pasarela (`WompiProvider.StatusOf`: ACTIVE; INACTIVE, DISABLED y BLOCKED; lo demás Unknown); la pantalla de pagos a terceros solo deja elegir Active. Un estado nuevo exige decidir si se puede pagar desde él en cada adaptador y en la pantalla (pendings/660) |
| PayoutsSourceAccountKind | CodeDesignPlus.Net.Microservice.Payments | enum | `PayoutsSourceAccount.Create` no guarda banco, tipo ni número de GatewayWallet y `WompiProvider.GetSourceAccountsAsync` marca WOMPI_ACCOUNT como GatewayWallet; la pantalla muestra banco y número solo de BankAccount. Un tipo nuevo exige qué datos guarda y cómo se muestra (pendings/660) |
| PayoutStatus | CodeDesignPlus.Net.Microservice.Payments | enum | máquina de estado del pago a tercero: `PayoutAggregate.Request` nace Requested y `WompiProvider.SubmitAsync` distingue AwaitingApproval de Processing; las transiciones por evento llegan en la etapa 7 (pendings/660) |
| RefundStatus | CodeDesignPlus.Net.Microservice.Payments | enum | máquina de estado del reembolso: `PaymentAggregate.RegisterRefund` no saca de un estado final (todos menos Pending) y `WompiProvider.ReadRefundNotificationAsync` traduce los estados de Wompi; un estado nuevo exige decidir si es final y su traducción (pendings/660) |
| SettlementDestination | CodeDesignPlus.Net.Microservice.Payments | enum | adónde fue el dinero de un giro de la pasarela: `SyncSettlementsCommandHandler` elige GatewayWallet cuando los pagos a terceros de la cuenta salen de la billetera de la pasarela (`PayoutsSourceAccountKind.GatewayWallet`) y entonces `SettlementAggregate.RecordKeptInGatewayWallet` lo guarda sin anunciarlo; con BankAccount, `RecordPaidOut` publica `SettlementPaidOutDomainEvent` y el producto lo asienta como traslado al banco. Un destino nuevo exige decidir si se anuncia y cómo lo lee el producto (pendings/660, B3.0) |
| TypePaymentMethod | CodeDesignPlus.Net.Microservice.Payments | sin clasificar | — |
