IF DB_ID('restaurante_db') IS NULL
    CREATE DATABASE restaurante_db;
GO

USE restaurante_db;
GO

IF OBJECT_ID('dbo.usuario') IS NULL
CREATE TABLE usuario (
  id BIGINT IDENTITY(1,1) PRIMARY KEY,
  nombre NVARCHAR(100) NOT NULL,
  apellido NVARCHAR(100) NOT NULL,
  email NVARCHAR(150) NOT NULL UNIQUE,
  password NVARCHAR(255) NOT NULL,
  rol NVARCHAR(20) NOT NULL DEFAULT 'MESERO',
  activo BIT NOT NULL DEFAULT 1,
  created_at DATETIME2 DEFAULT GETDATE(),
  updated_at DATETIME2 DEFAULT GETDATE(),
  CONSTRAINT CK_usuario_rol CHECK (rol IN ('ADMIN', 'MESERO', 'COCINERO', 'CAJERO'))
);
GO

IF OBJECT_ID('dbo.categoria') IS NULL
CREATE TABLE categoria (
  id BIGINT IDENTITY(1,1) PRIMARY KEY,
  nombre NVARCHAR(100) NOT NULL UNIQUE,
  descripcion NVARCHAR(255),
  activa BIT NOT NULL DEFAULT 1,
  created_at DATETIME2 DEFAULT GETDATE()
);
GO

IF OBJECT_ID('dbo.plato') IS NULL
CREATE TABLE plato (
  id BIGINT IDENTITY(1,1) PRIMARY KEY,
  nombre NVARCHAR(150) NOT NULL,
  descripcion NVARCHAR(MAX),
  precio DECIMAL(10,2) NOT NULL,
  disponible BIT NOT NULL DEFAULT 1,
  categoria_id BIGINT NOT NULL,
  created_at DATETIME2 DEFAULT GETDATE(),
  updated_at DATETIME2 DEFAULT GETDATE(),
  CONSTRAINT FK_plato_categoria FOREIGN KEY (categoria_id) REFERENCES categoria(id),
  CONSTRAINT CK_plato_precio CHECK (precio > 0)
);
GO

IF OBJECT_ID('dbo.mesa') IS NULL
CREATE TABLE mesa (
  id BIGINT IDENTITY(1,1) PRIMARY KEY,
  numero INT NOT NULL UNIQUE,
  capacidad INT NOT NULL,
  ubicacion NVARCHAR(100),
  estado NVARCHAR(20) DEFAULT 'DISPONIBLE',
  created_at DATETIME2 DEFAULT GETDATE(),
  CONSTRAINT CK_mesa_capacidad CHECK (capacidad > 0),
  CONSTRAINT CK_mesa_estado CHECK (estado IN ('DISPONIBLE', 'OCUPADA', 'RESERVADA'))
);
GO

IF OBJECT_ID('dbo.pedido') IS NULL
CREATE TABLE pedido (
  id BIGINT IDENTITY(1,1) PRIMARY KEY,
  mesa_id BIGINT NOT NULL,
  mesero_id BIGINT NOT NULL,
  estado NVARCHAR(20) DEFAULT 'PENDIENTE',
  total DECIMAL(10,2) DEFAULT 0.00,
  observaciones NVARCHAR(MAX),
  fecha_creacion DATETIME2 DEFAULT GETDATE(),
  fecha_cierre DATETIME2,
  CONSTRAINT FK_pedido_mesa FOREIGN KEY (mesa_id) REFERENCES mesa(id),
  CONSTRAINT FK_pedido_mesero FOREIGN KEY (mesero_id) REFERENCES usuario(id),
  CONSTRAINT CK_pedido_estado CHECK (estado IN ('PENDIENTE', 'EN_PREPARACION', 'LISTO', 'ENTREGADO', 'PAGADO', 'CANCELADO'))
);
GO

IF OBJECT_ID('dbo.detalle_pedido', 'U') IS NOT NULL
   AND OBJECT_ID('dbo.pedido_plato', 'U') IS NULL
    EXEC sp_rename 'dbo.detalle_pedido', 'pedido_plato';
GO

IF OBJECT_ID('dbo.pedido_plato', 'U') IS NULL
CREATE TABLE pedido_plato (
  id BIGINT IDENTITY(1,1) PRIMARY KEY,
  pedido_id BIGINT NOT NULL,
  plato_id BIGINT NOT NULL,
  cantidad INT NOT NULL,
  precio_unitario DECIMAL(10,2) NOT NULL,
  subtotal DECIMAL(10,2) NOT NULL,
  notas NVARCHAR(255),
  CONSTRAINT FK_pedido_plato_pedido FOREIGN KEY (pedido_id) REFERENCES pedido(id) ON DELETE CASCADE,
  CONSTRAINT FK_pedido_plato_plato FOREIGN KEY (plato_id) REFERENCES plato(id),
  CONSTRAINT CK_pedido_plato_cantidad CHECK (cantidad > 0)
);
GO

IF COL_LENGTH('dbo.plato', 'imagen') IS NULL
    ALTER TABLE plato ADD imagen NVARCHAR(255) NULL;
GO

IF OBJECT_ID('dbo.promocion') IS NULL
CREATE TABLE promocion (
  id BIGINT IDENTITY(1,1) PRIMARY KEY,
  nombre NVARCHAR(100) NOT NULL UNIQUE,
  descripcion NVARCHAR(255),
  tipo NVARCHAR(20) NOT NULL DEFAULT 'BENEFICIO',
  valor DECIMAL(10,2) NOT NULL DEFAULT 0,
  fecha_inicio DATETIME2 NOT NULL DEFAULT GETDATE(),
  fecha_fin DATETIME2 NOT NULL,
  activa BIT NOT NULL DEFAULT 1,
  created_at DATETIME2 DEFAULT GETDATE()
);
GO

DECLARE @sqlPromo NVARCHAR(MAX) = N'';
SELECT @sqlPromo = @sqlPromo + N'ALTER TABLE dbo.promocion DROP CONSTRAINT ' + QUOTENAME(name) + N';'
FROM sys.check_constraints
WHERE parent_object_id = OBJECT_ID('dbo.promocion')
  AND name IN ('CK_promocion_tipo', 'CK_promocion_valor', 'CK_promocion_porcentaje', 'CK_promocion_fechas');
IF LEN(@sqlPromo) > 0
    EXEC sp_executesql @sqlPromo;
GO

IF OBJECT_ID('dbo.caja_sesion') IS NULL
CREATE TABLE caja_sesion (
  id BIGINT IDENTITY(1,1) PRIMARY KEY,
  cajero_id BIGINT NOT NULL,
  fecha_apertura DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
  monto_inicial DECIMAL(10,2) NOT NULL DEFAULT 0,
  fecha_cierre DATETIME2 NULL,
  monto_final DECIMAL(10,2) NULL,
  diferencia DECIMAL(10,2) NULL,
  CONSTRAINT FK_caja_sesion_cajero FOREIGN KEY (cajero_id) REFERENCES usuario(id),
  CONSTRAINT CK_caja_sesion_monto CHECK (monto_inicial >= 0 AND (monto_final IS NULL OR monto_final >= 0))
);
GO

IF COL_LENGTH('dbo.caja_sesion', 'diferencia') IS NULL
    ALTER TABLE caja_sesion ADD diferencia DECIMAL(10,2) NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='UX_caja_sesion_abierta' AND object_id=OBJECT_ID('dbo.caja_sesion'))
    CREATE UNIQUE INDEX UX_caja_sesion_abierta ON dbo.caja_sesion(cajero_id) WHERE fecha_cierre IS NULL;
GO

IF OBJECT_ID('dbo.pago') IS NULL
CREATE TABLE pago (
  id BIGINT IDENTITY(1,1) PRIMARY KEY,
  mesa_id BIGINT NOT NULL,
  cajero_id BIGINT NOT NULL,
  caja_sesion_id BIGINT NULL,
  subtotal DECIMAL(10,2) NOT NULL,
  igv DECIMAL(10,2) NOT NULL,
  total DECIMAL(10,2) NOT NULL,
  fecha DATETIME2 DEFAULT GETDATE(),
  promocion_id BIGINT NULL,
  descuento DECIMAL(10,2) NOT NULL DEFAULT 0,
  CONSTRAINT FK_pago_mesa FOREIGN KEY (mesa_id) REFERENCES mesa(id),
  CONSTRAINT FK_pago_cajero FOREIGN KEY (cajero_id) REFERENCES usuario(id),
  CONSTRAINT FK_pago_caja_sesion FOREIGN KEY (caja_sesion_id) REFERENCES caja_sesion(id),
  CONSTRAINT FK_pago_promocion FOREIGN KEY (promocion_id) REFERENCES promocion(id),
  CONSTRAINT CK_pago_total_valido CHECK (total > 0 AND descuento >= 0)
);
GO

IF OBJECT_ID('dbo.pago_metodo') IS NULL
CREATE TABLE pago_metodo (
  id BIGINT IDENTITY(1,1) PRIMARY KEY,
  pago_id BIGINT NOT NULL,
  metodo NVARCHAR(20) NOT NULL,
  monto DECIMAL(10,2) NOT NULL,
  vuelto DECIMAL(10,2) NOT NULL DEFAULT 0,
  referencia NVARCHAR(100),
  orden INT NOT NULL DEFAULT 1,
  CONSTRAINT FK_pago_metodo_pago FOREIGN KEY (pago_id) REFERENCES pago(id) ON DELETE CASCADE,
  CONSTRAINT CK_pago_metodo_valor CHECK (metodo IN ('EFECTIVO', 'YAPE_PLIN', 'TARJETA_POS')),
  CONSTRAINT CK_pago_metodo_monto CHECK (monto > 0 AND vuelto >= 0)
);
GO

IF COL_LENGTH('dbo.pago', 'promocion_id') IS NULL
    ALTER TABLE pago ADD promocion_id BIGINT NULL;
GO
IF COL_LENGTH('dbo.pago', 'descuento') IS NULL
    ALTER TABLE pago ADD descuento DECIMAL(10,2) NOT NULL DEFAULT 0;
GO
IF OBJECT_ID('dbo.FK_pago_promocion') IS NULL
    ALTER TABLE pago ADD CONSTRAINT FK_pago_promocion FOREIGN KEY (promocion_id) REFERENCES promocion(id);
GO
IF OBJECT_ID('dbo.CK_pago_total_valido') IS NULL
    ALTER TABLE pago ADD CONSTRAINT CK_pago_total_valido CHECK (total > 0 AND descuento >= 0);
GO
IF COL_LENGTH('dbo.pago', 'caja_sesion_id') IS NULL
    ALTER TABLE pago ADD caja_sesion_id BIGINT NULL;
GO
IF OBJECT_ID('dbo.FK_pago_caja_sesion') IS NULL
    ALTER TABLE pago ADD CONSTRAINT FK_pago_caja_sesion FOREIGN KEY (caja_sesion_id) REFERENCES caja_sesion(id);
GO

IF COL_LENGTH('dbo.pedido', 'pago_id') IS NULL
    ALTER TABLE pedido ADD pago_id BIGINT NULL;
GO

IF OBJECT_ID('dbo.FK_pedido_pago') IS NULL
    ALTER TABLE pedido ADD CONSTRAINT FK_pedido_pago FOREIGN KEY (pago_id) REFERENCES pago(id);
GO

IF OBJECT_ID('dbo.insumo') IS NULL
CREATE TABLE insumo (
  id BIGINT IDENTITY(1,1) PRIMARY KEY,
  nombre NVARCHAR(150) NOT NULL UNIQUE,
  unidad NVARCHAR(20) NOT NULL,
  stock_actual DECIMAL(10,3) NOT NULL DEFAULT 0,
  stock_minimo DECIMAL(10,3) NOT NULL DEFAULT 0,
  activo BIT NOT NULL DEFAULT 1,
  created_at DATETIME2 DEFAULT GETDATE(),
  CONSTRAINT CK_insumo_stock CHECK (stock_actual >= 0 AND stock_minimo >= 0)
);
GO

IF OBJECT_ID('dbo.plato_insumo') IS NULL
CREATE TABLE plato_insumo (
  plato_id BIGINT NOT NULL,
  insumo_id BIGINT NOT NULL,
  cantidad DECIMAL(10,3) NOT NULL,
  PRIMARY KEY (plato_id, insumo_id),
  CONSTRAINT FK_pi_plato FOREIGN KEY (plato_id) REFERENCES plato(id) ON DELETE CASCADE,
  CONSTRAINT FK_pi_insumo FOREIGN KEY (insumo_id) REFERENCES insumo(id),
  CONSTRAINT CK_pi_cantidad CHECK (cantidad > 0)
);
GO

IF OBJECT_ID('dbo.movimiento_inventario') IS NULL
CREATE TABLE movimiento_inventario (
  id BIGINT IDENTITY(1,1) PRIMARY KEY,
  insumo_id BIGINT NOT NULL,
  tipo NVARCHAR(10) NOT NULL,
  cantidad DECIMAL(10,3) NOT NULL,
  usuario_id BIGINT NOT NULL,
  fecha DATETIME2 DEFAULT SYSDATETIME(),
  motivo NVARCHAR(255),
  CONSTRAINT FK_mi_insumo FOREIGN KEY (insumo_id) REFERENCES insumo(id),
  CONSTRAINT FK_mi_usuario FOREIGN KEY (usuario_id) REFERENCES usuario(id),
  CONSTRAINT CK_mi_tipo CHECK (tipo IN ('ENTRADA', 'SALIDA', 'AJUSTE')),
  CONSTRAINT CK_mi_cantidad CHECK (cantidad > 0)
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_pedido_estado_fecha' AND object_id=OBJECT_ID('dbo.pedido'))
    CREATE INDEX IX_pedido_estado_fecha ON dbo.pedido(estado, fecha_creacion);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_pedido_mesa_estado' AND object_id=OBJECT_ID('dbo.pedido'))
    CREATE INDEX IX_pedido_mesa_estado ON dbo.pedido(mesa_id, estado);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_pedido_plato_pedido' AND object_id=OBJECT_ID('dbo.pedido_plato'))
    CREATE INDEX IX_pedido_plato_pedido ON dbo.pedido_plato(pedido_id);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_pago_fecha' AND object_id=OBJECT_ID('dbo.pago'))
    CREATE INDEX IX_pago_fecha ON dbo.pago(fecha);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_pago_metodo_pago' AND object_id=OBJECT_ID('dbo.pago_metodo'))
    CREATE INDEX IX_pago_metodo_pago ON dbo.pago_metodo(pago_id);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_promocion_vigencia' AND object_id=OBJECT_ID('dbo.promocion'))
    CREATE INDEX IX_promocion_vigencia ON dbo.promocion(activa, fecha_fin);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_insumo_activo' AND object_id=OBJECT_ID('dbo.insumo'))
    CREATE INDEX IX_insumo_activo ON dbo.insumo(activo, nombre);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_movimiento_insumo_fecha' AND object_id=OBJECT_ID('dbo.movimiento_inventario'))
    CREATE INDEX IX_movimiento_insumo_fecha ON dbo.movimiento_inventario(insumo_id, fecha);
GO

IF NOT EXISTS (SELECT 1 FROM usuario)
INSERT INTO usuario (nombre, apellido, email, password, rol) VALUES
('Administrador', 'Sistema', 'admin@elbuensabor.pe', 'PBKDF2$100000$e+PQ8QykfQ6eu/uOy0XDEQ==$aQO8AkHzWJTIq8gBsNT+60XzUnur0ovmEOb5Xc44S9A=', 'ADMIN'),
('Juan', 'Perez', 'juan@elbuensabor.pe', 'PBKDF2$100000$OQX6COQZiEyAmmR9GWBpZQ==$oNxNpnvPoF4+Hkwpr7nT+0lGEkavD39XcNsd6AHVyFg=', 'MESERO'),
('Maria', 'Lopez', 'maria@elbuensabor.pe', 'PBKDF2$100000$yDE3Pcg31OHgW98IoLiTMA==$uS+mxPm5ptj9Y6hzaCHvdG1WAftyC6HAa/qirwX7RC0=', 'MESERO'),
('Carlos', 'Ramirez', 'carlos@elbuensabor.pe', 'PBKDF2$100000$zxD8sm3GoNJs+T65qwNPfA==$rbdxxMiJufokJSMnRszrv33vQ3hn4/+IZsV8/qfdlTg=', 'COCINERO'),
('Ana', 'Torres', 'ana@elbuensabor.pe', 'PBKDF2$100000$UQVsSfahl0Ie8Z4hycUKcA==$KQE1XtS8sFNlYorG4MxwH4WjRO5D97gjFUpz6rQjyT8=', 'CAJERO');
GO

UPDATE usuario SET password = 'PBKDF2$100000$e+PQ8QykfQ6eu/uOy0XDEQ==$aQO8AkHzWJTIq8gBsNT+60XzUnur0ovmEOb5Xc44S9A=' WHERE email = 'admin@elbuensabor.pe' AND password NOT LIKE 'PBKDF2$%';
UPDATE usuario SET password = 'PBKDF2$100000$OQX6COQZiEyAmmR9GWBpZQ==$oNxNpnvPoF4+Hkwpr7nT+0lGEkavD39XcNsd6AHVyFg=' WHERE email = 'juan@elbuensabor.pe' AND password NOT LIKE 'PBKDF2$%';
UPDATE usuario SET password = 'PBKDF2$100000$yDE3Pcg31OHgW98IoLiTMA==$uS+mxPm5ptj9Y6hzaCHvdG1WAftyC6HAa/qirwX7RC0=' WHERE email = 'maria@elbuensabor.pe' AND password NOT LIKE 'PBKDF2$%';
UPDATE usuario SET password = 'PBKDF2$100000$zxD8sm3GoNJs+T65qwNPfA==$rbdxxMiJufokJSMnRszrv33vQ3hn4/+IZsV8/qfdlTg=' WHERE email = 'carlos@elbuensabor.pe' AND password NOT LIKE 'PBKDF2$%';
UPDATE usuario SET password = 'PBKDF2$100000$UQVsSfahl0Ie8Z4hycUKcA==$KQE1XtS8sFNlYorG4MxwH4WjRO5D97gjFUpz6rQjyT8=' WHERE email = 'ana@elbuensabor.pe' AND password NOT LIKE 'PBKDF2$%';
GO

IF NOT EXISTS (SELECT 1 FROM categoria)
INSERT INTO categoria (nombre, descripcion) VALUES
('Entradas', 'Platos de entrada'),
('Platos de Fondo', 'Platos principales'),
('Bebidas', 'Jugos y refrescos'),
('Postres', 'Dulces y postres');
GO

IF NOT EXISTS (SELECT 1 FROM plato)
INSERT INTO plato (nombre, descripcion, precio, disponible, categoria_id) VALUES
('Papa a la Huancaina', 'Papa con crema de aji', 18.00, 1, 1),
('Ceviche Clasico', 'Pescado con limon y cebolla', 38.00, 1, 1),
('Lomo Saltado', 'Carne con papas y arroz', 35.00, 1, 2),
('Aji de Gallina', 'Pollo en crema de aji', 28.00, 1, 2),
('Arroz con Mariscos', 'Arroz con mariscos variados', 42.00, 1, 2),
('Chicha Morada', 'Bebida de maiz morado', 8.00, 1, 3),
('Limonada', 'Bebida de limon natural', 7.00, 1, 3),
('Suspiro a la Limena', 'Postre de manjar y merengue', 15.00, 1, 4);
GO

IF NOT EXISTS (SELECT 1 FROM insumo)
INSERT INTO insumo (nombre, unidad, stock_actual, stock_minimo) VALUES
('Papa', 'KG', 40.000, 8.000),
('Cebolla', 'KG', 25.000, 5.000),
('Aji amarillo', 'KG', 12.000, 3.000),
('Limon', 'KG', 20.000, 4.000),
('Pescado', 'KG', 15.000, 3.000),
('Carne', 'KG', 30.000, 6.000),
('Arroz', 'KG', 50.000, 10.000),
('Pollo', 'KG', 30.000, 6.000),
('Mariscos', 'KG', 18.000, 4.000),
('Maiz morado', 'KG', 12.000, 3.000),
('Azucar', 'KG', 20.000, 4.000),
('Manjar', 'KG', 8.000, 2.000),
('Merengue', 'KG', 6.000, 1.500),
('Aceite', 'L', 10.000, 2.000),
('Sal', 'KG', 10.000, 2.000);
GO

IF NOT EXISTS (SELECT 1 FROM plato_insumo)
INSERT INTO plato_insumo (plato_id, insumo_id, cantidad)
SELECT p.id, i.id, 0.300 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Papa a la Huancaina' AND i.nombre='Papa'
UNION ALL SELECT p.id, i.id, 0.050 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Papa a la Huancaina' AND i.nombre='Aji amarillo'
UNION ALL SELECT p.id, i.id, 0.030 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Papa a la Huancaina' AND i.nombre='Cebolla'
UNION ALL SELECT p.id, i.id, 0.005 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Papa a la Huancaina' AND i.nombre='Sal'
UNION ALL SELECT p.id, i.id, 0.250 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Ceviche Clasico' AND i.nombre='Pescado'
UNION ALL SELECT p.id, i.id, 0.100 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Ceviche Clasico' AND i.nombre='Limon'
UNION ALL SELECT p.id, i.id, 0.050 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Ceviche Clasico' AND i.nombre='Cebolla'
UNION ALL SELECT p.id, i.id, 0.005 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Ceviche Clasico' AND i.nombre='Sal'
UNION ALL SELECT p.id, i.id, 0.220 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Lomo Saltado' AND i.nombre='Carne'
UNION ALL SELECT p.id, i.id, 0.080 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Lomo Saltado' AND i.nombre='Cebolla'
UNION ALL SELECT p.id, i.id, 0.120 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Lomo Saltado' AND i.nombre='Arroz'
UNION ALL SELECT p.id, i.id, 0.020 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Lomo Saltado' AND i.nombre='Aceite'
UNION ALL SELECT p.id, i.id, 0.005 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Lomo Saltado' AND i.nombre='Sal'
UNION ALL SELECT p.id, i.id, 0.200 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Aji de Gallina' AND i.nombre='Pollo'
UNION ALL SELECT p.id, i.id, 0.060 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Aji de Gallina' AND i.nombre='Aji amarillo'
UNION ALL SELECT p.id, i.id, 0.100 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Aji de Gallina' AND i.nombre='Arroz'
UNION ALL SELECT p.id, i.id, 0.015 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Aji de Gallina' AND i.nombre='Aceite'
UNION ALL SELECT p.id, i.id, 0.005 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Aji de Gallina' AND i.nombre='Sal'
UNION ALL SELECT p.id, i.id, 0.150 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Arroz con Mariscos' AND i.nombre='Arroz'
UNION ALL SELECT p.id, i.id, 0.250 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Arroz con Mariscos' AND i.nombre='Mariscos'
UNION ALL SELECT p.id, i.id, 0.050 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Arroz con Mariscos' AND i.nombre='Cebolla'
UNION ALL SELECT p.id, i.id, 0.015 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Arroz con Mariscos' AND i.nombre='Aceite'
UNION ALL SELECT p.id, i.id, 0.005 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Arroz con Mariscos' AND i.nombre='Sal'
UNION ALL SELECT p.id, i.id, 0.080 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Chicha Morada' AND i.nombre='Maiz morado'
UNION ALL SELECT p.id, i.id, 0.030 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Chicha Morada' AND i.nombre='Azucar'
UNION ALL SELECT p.id, i.id, 0.020 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Chicha Morada' AND i.nombre='Limon'
UNION ALL SELECT p.id, i.id, 0.120 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Limonada' AND i.nombre='Limon'
UNION ALL SELECT p.id, i.id, 0.030 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Limonada' AND i.nombre='Azucar'
UNION ALL SELECT p.id, i.id, 0.100 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Suspiro a la Limena' AND i.nombre='Manjar'
UNION ALL SELECT p.id, i.id, 0.080 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Suspiro a la Limena' AND i.nombre='Merengue'
UNION ALL SELECT p.id, i.id, 0.020 FROM plato p CROSS JOIN insumo i WHERE p.nombre='Suspiro a la Limena' AND i.nombre='Azucar';
GO

IF NOT EXISTS (SELECT 1 FROM movimiento_inventario)
INSERT INTO movimiento_inventario (insumo_id, tipo, cantidad, usuario_id, motivo)
SELECT i.id, 'ENTRADA', i.stock_actual, (SELECT TOP 1 id FROM usuario ORDER BY id), 'Stock inicial'
FROM insumo i WHERE i.stock_actual > 0;
GO

IF NOT EXISTS (SELECT 1 FROM mesa)
INSERT INTO mesa (numero, capacidad, ubicacion, estado) VALUES
(1, 4, 'Salon principal', 'DISPONIBLE'),
(2, 4, 'Salon principal', 'DISPONIBLE'),
(3, 2, 'Salon principal', 'DISPONIBLE'),
(4, 6, 'Salon principal', 'DISPONIBLE'),
(5, 2, 'Salon principal', 'DISPONIBLE'),
(6, 4, 'Salon principal', 'DISPONIBLE'),
(7, 4, 'Terraza', 'DISPONIBLE'),
(8, 2, 'Terraza', 'DISPONIBLE'),
(9, 8, 'Terraza', 'DISPONIBLE'),
(10, 8, 'Terraza', 'DISPONIBLE');
GO

DECLARE @n1 NVARCHAR(100) = 'Regalo por cumpleaños';
DECLARE @n2 NVARCHAR(100) = 'Descuentos para clientes frecuentes';
DECLARE @n3 NVARCHAR(100) = 'Descuento por grupos';
DECLARE @d1 NVARCHAR(255) = 'Un postre, bebida o plato de cortesía.';
DECLARE @d2 NVARCHAR(255) = 'Beneficios exclusivos para clientes habituales.';
DECLARE @d3 NVARCHAR(255) = 'Precios especiales para grupos de 5 personas o más.';
IF NOT EXISTS (SELECT 1 FROM dbo.promocion WHERE nombre = @n1)
    INSERT INTO dbo.promocion (nombre, descripcion, tipo, valor, fecha_inicio, fecha_fin, activa)
    VALUES (@n1, @d1, 'BENEFICIO', 0, DATEADD(YEAR, -1, GETDATE()), DATEADD(YEAR, 10, GETDATE()), 1);

IF NOT EXISTS (SELECT 1 FROM dbo.promocion WHERE nombre = @n2)
    INSERT INTO dbo.promocion (nombre, descripcion, tipo, valor, fecha_inicio, fecha_fin, activa)
    VALUES (@n2, @d2, 'PORCENTAJE', 10, DATEADD(YEAR, -1, GETDATE()), DATEADD(YEAR, 10, GETDATE()), 1);

IF NOT EXISTS (SELECT 1 FROM dbo.promocion WHERE nombre = @n3)
    INSERT INTO dbo.promocion (nombre, descripcion, tipo, valor, fecha_inicio, fecha_fin, activa)
    VALUES (@n3, @d3, 'PORCENTAJE', 15, DATEADD(YEAR, -1, GETDATE()), DATEADD(YEAR, 10, GETDATE()), 1);

ALTER TABLE dbo.promocion WITH CHECK ADD CONSTRAINT CK_promocion_tipo CHECK (tipo IN ('BENEFICIO', 'PORCENTAJE', 'FIJO'));
ALTER TABLE dbo.promocion WITH CHECK ADD CONSTRAINT CK_promocion_valor CHECK ((tipo = 'BENEFICIO' AND valor = 0) OR (tipo = 'PORCENTAJE' AND valor > 0 AND valor < 100) OR (tipo = 'FIJO' AND valor > 0));
ALTER TABLE dbo.promocion WITH CHECK ADD CONSTRAINT CK_promocion_fechas CHECK (CAST(fecha_fin AS DATE) >= CAST(fecha_inicio AS DATE));
GO

IF OBJECT_ID('dbo.incidente') IS NULL
CREATE TABLE incidente (
  id BIGINT IDENTITY(1,1) PRIMARY KEY,
  descripcion NVARCHAR(MAX) NOT NULL,
  categoria NVARCHAR(30) NOT NULL,
  prioridad NVARCHAR(20) NOT NULL,
  estado NVARCHAR(20) NOT NULL DEFAULT 'PENDIENTE',
  responsable_id BIGINT NOT NULL,
  asignado_id BIGINT NULL,
  fecha DATE NOT NULL DEFAULT CAST(SYSDATETIME() AS DATE),
  hora TIME(0) NOT NULL DEFAULT CAST(SYSDATETIME() AS TIME),
  acciones NVARCHAR(MAX),
  observaciones NVARCHAR(MAX),
  fecha_cierre DATETIME2 NULL,
  created_at DATETIME2 DEFAULT SYSDATETIME(),
  updated_at DATETIME2 DEFAULT SYSDATETIME(),
  CONSTRAINT FK_incidente_responsable FOREIGN KEY (responsable_id) REFERENCES usuario(id),
  CONSTRAINT FK_incidente_asignado FOREIGN KEY (asignado_id) REFERENCES usuario(id),
  CONSTRAINT CK_incidente_categoria CHECK (categoria IN ('COCINA', 'ATENCION_CLIENTE', 'CAJA', 'INVENTARIO', 'INFRAESTRUCTURA', 'SEGURIDAD')),
  CONSTRAINT CK_incidente_prioridad CHECK (prioridad IN ('BAJO', 'MEDIO', 'ALTO', 'CRITICO')),
  CONSTRAINT CK_incidente_estado CHECK (estado IN ('PENDIENTE', 'EN_PROCESO', 'RESUELTO', 'CERRADO'))
);
GO

IF OBJECT_ID('dbo.incidente_seguimiento') IS NULL
CREATE TABLE incidente_seguimiento (
  id BIGINT IDENTITY(1,1) PRIMARY KEY,
  incidente_id BIGINT NOT NULL,
  usuario_id BIGINT NOT NULL,
  fecha DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
  accion NVARCHAR(255) NOT NULL,
  observacion NVARCHAR(MAX),
  CONSTRAINT FK_incidente_seguimiento_incidente FOREIGN KEY (incidente_id) REFERENCES incidente(id) ON DELETE CASCADE,
  CONSTRAINT FK_incidente_seguimiento_usuario FOREIGN KEY (usuario_id) REFERENCES usuario(id)
);
GO

IF OBJECT_ID('dbo.incidente_evidencia') IS NULL
CREATE TABLE incidente_evidencia (
  id BIGINT IDENTITY(1,1) PRIMARY KEY,
  incidente_id BIGINT NOT NULL,
  nombre_archivo NVARCHAR(255) NOT NULL,
  ruta NVARCHAR(500) NOT NULL,
  tipo NVARCHAR(20) NOT NULL DEFAULT 'DOCUMENTO',
  peso BIGINT NOT NULL DEFAULT 0,
  usuario_id BIGINT NOT NULL,
  fecha DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
  CONSTRAINT FK_incidente_evidencia_incidente FOREIGN KEY (incidente_id) REFERENCES incidente(id) ON DELETE CASCADE,
  CONSTRAINT FK_incidente_evidencia_usuario FOREIGN KEY (usuario_id) REFERENCES usuario(id),
  CONSTRAINT CK_incidente_evidencia_tipo CHECK (tipo IN ('IMAGEN', 'DOCUMENTO')),
  CONSTRAINT CK_incidente_evidencia_peso CHECK (peso >= 0)
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_incidente_estado_fecha' AND object_id=OBJECT_ID('dbo.incidente'))
    CREATE INDEX IX_incidente_estado_fecha ON dbo.incidente(estado, fecha, hora);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_incidente_categoria_prioridad' AND object_id=OBJECT_ID('dbo.incidente'))
    CREATE INDEX IX_incidente_categoria_prioridad ON dbo.incidente(categoria, prioridad);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_incidente_seguimiento_incidente' AND object_id=OBJECT_ID('dbo.incidente_seguimiento'))
    CREATE INDEX IX_incidente_seguimiento_incidente ON dbo.incidente_seguimiento(incidente_id, fecha);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_incidente_evidencia_incidente' AND object_id=OBJECT_ID('dbo.incidente_evidencia'))
    CREATE INDEX IX_incidente_evidencia_incidente ON dbo.incidente_evidencia(incidente_id, fecha);
GO

IF NOT EXISTS (SELECT 1 FROM incidente) AND EXISTS (SELECT 1 FROM usuario WHERE rol = 'ADMIN')
BEGIN
    DECLARE @adminId BIGINT = (SELECT TOP 1 id FROM usuario WHERE rol = 'ADMIN' ORDER BY id);
    DECLARE @meseroId BIGINT = (SELECT TOP 1 id FROM usuario WHERE rol = 'MESERO' ORDER BY id);
    DECLARE @cocineroId BIGINT = (SELECT TOP 1 id FROM usuario WHERE rol = 'COCINERO' ORDER BY id);

    INSERT INTO incidente (descripcion, categoria, prioridad, estado, responsable_id, asignado_id, fecha, hora, acciones, observaciones, fecha_cierre)
    VALUES ('Retraso en la salida de comandas durante el turno de almuerzo.', 'COCINA', 'ALTO', 'EN_PROCESO', @adminId, @cocineroId,
            CAST(DATEADD(DAY, -1, SYSDATETIME()) AS DATE), '12:35',
            'Se reforzó el orden de los pedidos y se coordinó con el mesero de salón.',
            'Revisar la carga de comandas en el siguiente turno.', NULL);

    INSERT INTO incidente (descripcion, categoria, prioridad, estado, responsable_id, asignado_id, fecha, hora, acciones, observaciones, fecha_cierre)
    VALUES ('Cliente reportó demora en la atención de su mesa.', 'ATENCION_CLIENTE', 'MEDIO', 'RESUELTO', @adminId, @meseroId,
            CAST(DATEADD(DAY, -3, SYSDATETIME()) AS DATE), '20:10',
            'Se pidió disculpas al cliente y se priorizó el servicio de su mesa.',
            'El cliente quedó conforme con la solución.', NULL);

    INSERT INTO incidente (descripcion, categoria, prioridad, estado, responsable_id, asignado_id, fecha, hora, acciones, observaciones, fecha_cierre)
    VALUES ('Diferencia de monto detectada al cierre de caja.', 'CAJA', 'CRITICO', 'CERRADO', @adminId, @meseroId,
            CAST(DATEADD(DAY, -7, SYSDATETIME()) AS DATE), '23:15',
            'Se revisaron los comprobantes y se regularizó la diferencia.',
            'Se reforzó la validación de pagos divididos.', CAST(DATEADD(DAY, -7, SYSDATETIME()) AS DATETIME2));

    DECLARE @idUno BIGINT = (SELECT MIN(id) FROM incidente WHERE categoria = 'COCINA' AND estado = 'EN_PROCESO');
    DECLARE @idDos BIGINT = (SELECT MIN(id) FROM incidente WHERE categoria = 'ATENCION_CLIENTE' AND estado = 'RESUELTO');
    DECLARE @idTres BIGINT = (SELECT MIN(id) FROM incidente WHERE categoria = 'CAJA' AND estado = 'CERRADO');

    IF @idUno IS NOT NULL AND NOT EXISTS (SELECT 1 FROM incidente_seguimiento WHERE incidente_id = @idUno)
    BEGIN
        INSERT INTO incidente_seguimiento (incidente_id, usuario_id, accion, observacion)
        VALUES (@idUno, @adminId, 'Incidente registrado', 'Se recibió el reporte del equipo de cocina.'),
               (@idUno, @adminId, 'Coordinación con cocina', 'Se redistribuyeron las comandas pendientes.');
    END

    IF @idDos IS NOT NULL AND NOT EXISTS (SELECT 1 FROM incidente_seguimiento WHERE incidente_id = @idDos)
    BEGIN
        INSERT INTO incidente_seguimiento (incidente_id, usuario_id, accion, observacion)
        VALUES (@idDos, @adminId, 'Atención inmediata al cliente', 'Se atendió el reclamo y se priorizó la mesa.');
    END

    IF @idTres IS NOT NULL AND NOT EXISTS (SELECT 1 FROM incidente_seguimiento WHERE incidente_id = @idTres)
    BEGIN
        INSERT INTO incidente_seguimiento (incidente_id, usuario_id, accion, observacion)
        VALUES (@idTres, @adminId, 'Revisión de comprobantes', 'Se validaron los pagos y se regularizó la diferencia.'),
               (@idTres, @adminId, 'Incidente cerrado', 'Se documentó la solución y se archivó el caso.');
    END
END
GO
