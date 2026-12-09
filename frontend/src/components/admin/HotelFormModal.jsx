import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";
import {
  Alert,
  Box,
  AlertIcon,
  Button,
  FormControl,
  FormErrorMessage,
  FormHelperText,
  FormLabel,
  HStack,
  Icon,
  Input,
  Modal,
  ModalBody,
  ModalCloseButton,
  ModalContent,
  ModalFooter,
  ModalHeader,
  ModalOverlay,
  Select,
  SimpleGrid,
  Stack,
  Text,
  Textarea,
} from "@chakra-ui/react";
import { FaStar } from "react-icons/fa";
import ImagePicker from "./ImagePicker";
import ServicesEditor, { serviceError } from "./ServicesEditor";
import LocationPicker from "../map/LocationPicker";
import { COUNTRIES } from "../../constants/countries";
import { countryName } from "../../i18n/names";
import { adminCreateHotel, adminUpdateHotel } from "../../services/admin";

const EMPTY = {
  name: "",
  description: "",
  rating: 3,
  services: {},
  country: "",
  state: "",
  city: "",
  street: "",
  postalCode: "",
  latitude: null,
  longitude: null,
};

const parseAddress = (json) => {
  try {
    return JSON.parse(json) || {};
  } catch {
    return {};
  }
};

// Same limits as CreateHotelCommandValidator / AddressValidator on the backend.
const validate = (v, isEdit, fileCount, t) => ({
  name: (!v.name.trim() && t("admin.hotels.form.errors.name")) || (v.name.length > 100 && t("forms.maxChars", { count: 100 })),
  // The database column holds 2000 characters.
  description: (!v.description.trim() && t("admin.hotels.form.errors.description")) || (v.description.length > 2000 && t("forms.maxChars", { count: 2000 })),
  country: !v.country && t("forms.chooseCountry"),
  state: (!v.state.trim() && t("forms.enterState")) || (v.state.length > 100 && t("forms.maxChars", { count: 100 })),
  city: (!v.city.trim() && t("forms.enterCity")) || (v.city.length > 100 && t("forms.maxChars", { count: 100 })),
  street: (!v.street.trim() && t("forms.enterStreet")) || (v.street.length > 200 && t("forms.maxChars", { count: 200 })),
  postalCode: (!v.postalCode.trim() && t("forms.enterPostalCode")) || (v.postalCode.length > 20 && t("forms.maxChars", { count: 20 })),
  images: !isEdit && fileCount === 0 && t("forms.addPhoto"),
  services: Object.values(v.services).some(serviceError) && t("admin.hotels.form.errors.services"),
});

/** Create a hotel (hotel = null) or edit one (hotel = API hotel details). */
function HotelFormModal({ isOpen, onClose, hotel, onSaved }) {
  const { t } = useTranslation();
  const isEdit = Boolean(hotel);
  const [values, setValues] = useState(EMPTY);
  const [files, setFiles] = useState([]);
  const [touched, setTouched] = useState({});
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");
  const [filledFromMap, setFilledFromMap] = useState(false);

  useEffect(() => {
    if (!isOpen) return;
    const a = hotel ? parseAddress(hotel.jsonAddress) : {};
    setValues(
      hotel
        ? {
            name: hotel.name ?? "",
            description: hotel.description ?? "",
            rating: hotel.rating || 3,
            services: Object.fromEntries(
              (hotel.services ?? []).map((s) => [s.type, { price: s.price, description: s.description ?? "" }])
            ),
            country: a.Country ?? "",
            state: a.State ?? "",
            city: a.City ?? "",
            street: a.Street ?? "",
            postalCode: a.PostalCode ?? "",
            latitude: hotel.latitude ?? null,
            longitude: hotel.longitude ?? null,
          }
        : EMPTY
    );
    setFiles([]);
    setTouched({});
    setError("");
    setFilledFromMap(false);
  }, [isOpen, hotel]);

  const errors = validate(values, isEdit, files.length, t);
  const hasErrors = Object.values(errors).some(Boolean);
  const invalid = (name) => Boolean(touched[name] && errors[name]);

  const field = (name) => ({
    value: values[name],
    onChange: (e) => setValues((v) => ({ ...v, [name]: e.target.value })),
    onBlur: () => setTouched((prev) => ({ ...prev, [name]: true })),
  });

  const countries = values.country && !COUNTRIES.includes(values.country) ? [values.country, ...COUNTRIES] : COUNTRIES;

  const point = values.latitude != null && values.longitude != null ? { latitude: values.latitude, longitude: values.longitude } : null;
  const setPoint = (p) => setValues((v) => ({ ...v, latitude: p?.latitude ?? null, longitude: p?.longitude ?? null }));

  // The pin moved: take the address from the map. Parts the map doesn't know (often the postal code)
  // keep what was typed, and the admin can correct anything afterwards.
  const fillAddress = (found) => {
    const country = COUNTRIES.find((c) => c.toLowerCase() === found.country?.toLowerCase()) ?? found.country;
    const take = (next, current, max) => (next ? next.slice(0, max) : current);
    setValues((v) => ({
      ...v,
      country: take(country, v.country, 100),
      state: take(found.state, v.state, 100),
      city: take(found.city, v.city, 100),
      street: take(found.street, v.street, 200),
      postalCode: take(found.postalCode, v.postalCode, 20),
    }));
    setTouched((prev) => ({ ...prev, country: true, state: true, city: true, street: true, postalCode: true }));
    setFilledFromMap(true);
  };

  const handleSubmit = async (e) => {
    e.preventDefault();
    if (hasErrors) {
      setTouched(Object.fromEntries(Object.keys(errors).map((k) => [k, true])));
      return;
    }

    // Field names match CreateHotelForm / UpdateHotelForm on the backend.
    const data = new FormData();
    data.append("Name", values.name.trim());
    data.append("Description", values.description.trim());
    data.append("Rating", values.rating);
    // A multipart form can't carry a list of objects, so the services go as JSON (see CreateHotelForm).
    data.append(
      "Services",
      JSON.stringify(
        Object.entries(values.services).map(([type, s]) => ({
          type,
          price: Number(s.price) || 0,
          description: s.description?.trim() || null,
        }))
      )
    );
    data.append("Country", values.country);
    data.append("State", values.state.trim());
    data.append("City", values.city.trim());
    data.append("Street", values.street.trim());
    data.append("PostalCode", values.postalCode.trim());
    if (values.latitude != null && values.longitude != null) {
      data.append("Latitude", String(values.latitude));
      data.append("Longitude", String(values.longitude));
    }
    files.forEach((f) => data.append("Images", f));

    setSaving(true);
    setError("");
    const result = isEdit ? await adminUpdateHotel(hotel.id, data) : await adminCreateHotel(data);
    setSaving(false);

    if (!result.ok) {
      setError(result.message);
      return;
    }
    onSaved(isEdit ? t("admin.hotels.form.updated") : t("admin.hotels.form.created"));
    onClose();
  };

  return (
    <Modal isOpen={isOpen} onClose={saving ? () => {} : onClose} size="3xl" scrollBehavior="inside">
      <ModalOverlay backdropFilter="blur(2px)" />
      <ModalContent as="form" onSubmit={handleSubmit} borderRadius="2xl" noValidate>
        <ModalHeader>{isEdit ? t("admin.hotels.form.editTitle", { name: hotel.name }) : t("admin.hotels.form.new")}</ModalHeader>
        <ModalCloseButton isDisabled={saving} />
        <ModalBody>
          <Stack spacing={5}>
            <FormControl isRequired isInvalid={invalid("name")}>
              <FormLabel fontSize="sm">{t("admin.form.name")}</FormLabel>
              <Input {...field("name")} maxLength={100} autoFocus />
              <FormErrorMessage>{errors.name}</FormErrorMessage>
            </FormControl>

            <FormControl isRequired isInvalid={invalid("description")}>
              <FormLabel fontSize="sm">{t("forms.description")}</FormLabel>
              <Textarea {...field("description")} rows={5} maxLength={2000} />
              <FormHelperText textAlign="right">{values.description.length} / 2000</FormHelperText>
              <FormErrorMessage>{errors.description}</FormErrorMessage>
            </FormControl>

            <FormControl isRequired>
              <FormLabel fontSize="sm">{t("hotels.sort.class")}</FormLabel>
              <HStack spacing={1}>
                {[1, 2, 3, 4, 5].map((r) => (
                  <Button
                    key={r}
                    size="sm"
                    variant="ghost"
                    px={1}
                    minW={8}
                    onClick={() => setValues((v) => ({ ...v, rating: r }))}
                    aria-label={t("admin.hotels.form.stars", { count: r })}
                    aria-pressed={values.rating === r}
                  >
                    <Icon as={FaStar} boxSize={5} color={r <= values.rating ? "accent.400" : "gray.300"} />
                  </Button>
                ))}
                <Text fontSize="sm" color="gray.500" pl={1}>
                  {values.rating} / 5
                </Text>
              </HStack>
            </FormControl>

            <FormControl isInvalid={Boolean(errors.services)}>
              <FormLabel fontSize="sm">{t("hotels.facilities")}</FormLabel>
              <FormHelperText mt={0} mb={2}>
                {t("admin.hotels.form.facilitiesHint")}
              </FormHelperText>
              <ServicesEditor value={values.services} onChange={(services) => setValues((v) => ({ ...v, services }))} />
              <FormErrorMessage>{errors.services}</FormErrorMessage>
            </FormControl>

            <Box pt={2}>
              <Text fontWeight="semibold">{t("admin.hotels.form.mapTitle")}</Text>
              <Text fontSize="sm" color="gray.500">
                {t("admin.hotels.form.mapHint")}
              </Text>
            </Box>
            {isOpen && <LocationPicker value={point} onChange={setPoint} onAddressFound={fillAddress} />}

            <HStack justify="space-between" pt={2}>
              <Text fontWeight="semibold">{t("forms.address")}</Text>
              {filledFromMap && (
                <Text fontSize="xs" color="brand.600" bg="brand.50" px={2} py={0.5} borderRadius="full">
                  {t("admin.hotels.form.fromMap")}
                </Text>
              )}
            </HStack>
            <SimpleGrid columns={{ base: 1, sm: 2 }} spacing={4}>
              <FormControl isRequired isInvalid={invalid("country")}>
                <FormLabel fontSize="sm">{t("listing.country")}</FormLabel>
                <Select {...field("country")} placeholder={t("forms.chooseCountry")}>
                  {countries.map((c) => (
                    <option key={c} value={c}>
                      {countryName(c)}
                    </option>
                  ))}
                </Select>
                <FormErrorMessage>{errors.country}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired isInvalid={invalid("state")}>
                <FormLabel fontSize="sm">{t("forms.state")}</FormLabel>
                <Input {...field("state")} maxLength={100} />
                <FormErrorMessage>{errors.state}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired isInvalid={invalid("city")}>
                <FormLabel fontSize="sm">{t("forms.city")}</FormLabel>
                <Input {...field("city")} maxLength={100} />
                <FormErrorMessage>{errors.city}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired isInvalid={invalid("postalCode")}>
                <FormLabel fontSize="sm">{t("forms.postalCode")}</FormLabel>
                <Input {...field("postalCode")} maxLength={20} />
                <FormErrorMessage>{errors.postalCode}</FormErrorMessage>
              </FormControl>
            </SimpleGrid>
            <FormControl isRequired isInvalid={invalid("street")}>
              <FormLabel fontSize="sm">{t("forms.street")}</FormLabel>
              <Input {...field("street")} maxLength={200} />
              <FormErrorMessage>{errors.street}</FormErrorMessage>
            </FormControl>

            <FormControl isRequired={!isEdit} isInvalid={invalid("images")}>
              <FormLabel fontSize="sm">{t("forms.photos")}</FormLabel>
              <ImagePicker files={files} onChange={setFiles} existing={hotel?.images?.filter(Boolean) ?? []} isInvalid={invalid("images")} />
              <FormErrorMessage>{errors.images}</FormErrorMessage>
            </FormControl>

            {error && (
              <Alert status="error" borderRadius="md">
                <AlertIcon />
                {error}
              </Alert>
            )}
          </Stack>
        </ModalBody>
        <ModalFooter gap={3}>
          <Button variant="ghost" onClick={onClose} isDisabled={saving}>
            {t("common.cancel")}
          </Button>
          <Button type="submit" isLoading={saving} loadingText={files.length ? t("forms.uploadingPhotos") : t("forms.savingEllipsis")}>
            {isEdit ? t("forms.saveChanges") : t("admin.hotels.form.create")}
          </Button>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default HotelFormModal;
